using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Data.SqlClient;
using Polly;
using MultiSourceData.Configuration;

namespace MultiSourceData
{
    class Program
    {
        private static ILogger? _logger;
        private static readonly ConcurrentDictionary<string, bool> _seenIds = new();
        private static readonly int MaxRetryAttempts = 3;
        private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

        static async Task Main()
        {
            using var loggerFactory = LoggerFactory.Create(builder =>
            {
                builder
                    .AddConsole()
                    .SetMinimumLevel(LogLevel.Information);
            });
            
            _logger = loggerFactory.CreateLogger<Program>();

            try
            {
                _logger.LogInformation("Data Sync Application Started");

                Console.WriteLine("Enter full path to profile JSON file:");

                var profilePath = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(profilePath) || !File.Exists(profilePath))
                {
                    _logger.LogError("Invalid file path: {Path}", profilePath);

                    Console.WriteLine("Invalid file path.");

                    return;
                }

                var config = LoadConfiguration.LoadProfile(profilePath);

                await ExecuteProfileAsync(config);

                _logger.LogInformation("Execution finished successfully");

                Console.WriteLine("Execution finished.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Application failed with error");

                Console.WriteLine($"Critical error: {ex.Message}");
            }
        }

        

        static Dictionary<string, object?> TransformDatabaseRow(SqlDataReader reader, Dictionary<string, string> fields)
        {
            var item = new Dictionary<string, object?>();
            
            foreach (var kvp in fields)
            {
                try
                {
                    var value = reader[kvp.Value];
                    item[kvp.Key] = value == DBNull.Value ? null : value;
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Error reading field {Field} from database", kvp.Value);
                    item[kvp.Key] = null;
                }
            }
            
            return item;
        }

        static async IAsyncEnumerable<List<Dictionary<string, object?>>> FetchDataFromDatabaseAsync(
            string connectionString, 
            string tableName, 
            Dictionary<string, string> fields,
            int batchSize = 1000)
        {
            if (batchSize <= 0) batchSize = 1000;
            
            // التحقق من أسماء الجدول والحقول لمنع SQL Injection
            if (!IsValidSqlIdentifier(tableName))
                throw new ArgumentException($"Invalid table name: {tableName}");

            foreach (var field in fields.Values)
            {
                if (!IsValidSqlIdentifier(field))
                    throw new ArgumentException($"Invalid field name: {field}");
            }

            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            
            var selectColumns = string.Join(", ", fields.Values.Select(f => $"[{f}]"));
            var commandText = $"SELECT {selectColumns} FROM [{tableName}]";
            
            _logger?.LogInformation("Fetching data from database table: {Table}", tableName);
            
            await using var command = new SqlCommand(commandText, connection);
            await using var reader = await command.ExecuteReaderAsync();
            
            var batch = new List<Dictionary<string, object?>>();
            int recordCount = 0;

            while (await reader.ReadAsync())
            {
                var item = TransformDatabaseRow(reader, fields);
                
                // Skip duplicates using Id
                if (item.TryGetValue("Id", out var idValue) && idValue != null)
                {
                    var idString = idValue.ToString();
                    if (!_seenIds.TryAdd(idString!, true))
                    {
                        _logger?.LogDebug("Skipped duplicate record with Id: {Id}", idString);
                        continue;
                    }
                }
                
                batch.Add(item);
                recordCount++;

                if (batch.Count >= batchSize)
                {
                    _logger?.LogDebug("Yielded batch of {Count} records from database", batch.Count);
                    yield return batch;
                    batch = new List<Dictionary<string, object?>>();
                }
            }

            if (batch.Count > 0)
            {
                _logger?.LogDebug("Yielded final batch of {Count} records from database", batch.Count);
                yield return batch;
            }
            
            _logger?.LogInformation("Total records fetched from database: {Count}", recordCount);
        }

        static bool IsValidSqlIdentifier(string identifier)
        {
            if (string.IsNullOrWhiteSpace(identifier))
                return false;
                
            // قاعدة بيانات بسيطة لمنع SQL Injection
            return identifier.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '.');
        }

        static async IAsyncEnumerable<List<Dictionary<string, object?>>> FetchDataFromApiAsync(
            HttpClient client,
            string sourceEndpoint,
            int pageSize,
            string pageParam,
            string pageSizeParam,
            Dictionary<string, string> fields,
            string authToken = null!)
        {
            if (!string.IsNullOrEmpty(authToken))
            {
                client.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", authToken);
            }

            int page = 1;
            int emptyPagesCount = 0;
            const int maxEmptyPages = 3;

            var retryPolicy = Policy
                .Handle<HttpRequestException>()
                .OrResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode && (int)r.StatusCode >= 500)
                .WaitAndRetryAsync(
                    MaxRetryAttempts,
                    retryAttempt => RetryDelay,
                    onRetry: (outcome, timeSpan, retryCount, context) =>
                    {
                        _logger?.LogWarning("Retry {RetryCount} after {TimeSpan} due to: {Exception}", 
                            retryCount, timeSpan, outcome.Exception?.Message ?? outcome.Result?.StatusCode.ToString());
                    });

            while (true)
            {
                var url = $"{sourceEndpoint}?{pageParam}={page}&{pageSizeParam}={pageSize}";
                _logger?.LogDebug("Fetching page {Page} from API", page);

                HttpResponseMessage response = null!;
                try
                {
                    response = await retryPolicy.ExecuteAsync(async () =>
                    {
                        var request = new HttpRequestMessage(HttpMethod.Get, url);
                        return await client.SendAsync(request);
                    });
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Failed to fetch page {Page} after retries", page);
                    yield break;
                }

                if (!response.IsSuccessStatusCode)
                {
                    _logger?.LogError("Failed to fetch page {Page}: {StatusCode}", page, response.StatusCode);
                    yield break;
                }

                var json = await response.Content.ReadAsStringAsync();
                JsonDocument document;
                
                try
                {
                    document = JsonDocument.Parse(json);
                }
                catch (JsonException ex)
                {
                    _logger?.LogError(ex, "Invalid JSON response from page {Page}", page);
                    yield break;
                }

                using (document)
                {
                    if (document.RootElement.ValueKind != JsonValueKind.Array)
                    {
                        _logger?.LogError("Expected JSON array from page {Page}", page);
                        yield break;
                    }

                    var arrayLength = document.RootElement.GetArrayLength();
                    if (arrayLength == 0)
                    {
                        emptyPagesCount++;
                        _logger?.LogDebug("Empty page {Page} received", page);
                        
                        if (emptyPagesCount >= maxEmptyPages)
                        {
                            _logger?.LogInformation("Stopping after {Count} empty pages", emptyPagesCount);
                            yield break;
                        }
                        
                        page++;
                        continue;
                    }

                    emptyPagesCount = 0;
                    var transformed = new List<Dictionary<string, object?>>();
                    
                    foreach (var element in document.RootElement.EnumerateArray())
                    {
                        try
                        {
                            var item = TransformJsonElement(element, fields);
                            
                            if (item.TryGetValue("Id", out var idValue) && idValue != null)
                            {
                                var idString = idValue.ToString();
                                if (!_seenIds.TryAdd(idString!, true))
                                {
                                    _logger?.LogDebug("Skipped duplicate record with Id: {Id}", idString);
                                    continue;
                                }
                            }
                            
                            transformed.Add(item);
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogWarning(ex, "Error transforming record on page {Page}", page);
                        }
                    }

                    if (transformed.Count > 0)
                    {
                        _logger?.LogInformation("Fetched {Count} records from page {Page}", transformed.Count, page);
                        yield return transformed;
                    }

                    if (arrayLength < pageSize)
                    {
                        _logger?.LogDebug("Last page detected (received {Count} out of {PageSize})", arrayLength, pageSize);
                        yield break;
                    }

                    page++;
                }
            }
        }

        static Dictionary<string, object?> TransformJsonElement(JsonElement element, Dictionary<string, string> fields)
        {
            var item = new Dictionary<string, object?>();
            
            foreach (var rule in fields)
            {
                var fieldPath = rule.Value.Split('.');
                JsonElement currentElement = element;
                bool fieldFound = true;

                // معالجة المسارات المتداخلة مثل "user.address.city"
                for (int i = 0; i < fieldPath.Length; i++)
                {
                    if (currentElement.ValueKind == JsonValueKind.Object && 
                        currentElement.TryGetProperty(fieldPath[i], out var nestedElement))
                    {
                        currentElement = nestedElement;
                    }
                    else
                    {
                        fieldFound = false;
                        break;
                    }
                }

                if (!fieldFound)
                {
                    _logger?.LogDebug("Field {Field} not found in source", rule.Value);
                    continue;
                }

                try
                {
                    item[rule.Key] = currentElement.ValueKind switch
                    {
                        JsonValueKind.Null => null,
                        JsonValueKind.String => currentElement.GetString(),
                        JsonValueKind.Number => currentElement.TryGetInt64(out long longVal) ? longVal :
                                              currentElement.TryGetDecimal(out decimal decimalVal) ? decimalVal :
                                              currentElement.GetDouble(),
                        JsonValueKind.True => true,
                        JsonValueKind.False => false,
                        JsonValueKind.Array => currentElement.GetRawText(), // معالجة المصفوفات كنص
                        _ => currentElement.GetRawText()
                    };
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning(ex, "Error transforming field {Field}", rule.Key);
                    item[rule.Key] = null;
                }
            }
            
            return item;
        }

        static async Task<bool> SendDataAsync(
            HttpClient client,
            string targetEndpoint,
            List<Dictionary<string, object?>> data,
            int batchNumber,
            string authToken = null!)
        {
            if (data == null || data.Count == 0)
            {
                _logger?.LogWarning("Attempted to send empty batch {Batch}", batchNumber);
                return true;
            }

            if (!string.IsNullOrEmpty(authToken))
            {
                client.DefaultRequestHeaders.Authorization = 
                    new AuthenticationHeaderValue("Bearer", authToken);
            }

            var retryPolicy = Policy
                .Handle<HttpRequestException>()
                .OrResult<HttpResponseMessage>(r => !r.IsSuccessStatusCode && (int)r.StatusCode >= 500)
                .WaitAndRetryAsync(
                    MaxRetryAttempts,
                    retryAttempt => RetryDelay,
                    onRetry: (outcome, timeSpan, retryCount, context) =>
                    {
                        _logger?.LogWarning("Retry {RetryCount} for sending batch {Batch} after {TimeSpan}", 
                            retryCount, batchNumber, timeSpan);
                    });

            try
            {
                var jsonOptions = new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                    WriteIndented = false
                };
                
                var payload = new StringContent(
                    JsonSerializer.Serialize(data, jsonOptions), 
                    Encoding.UTF8, 
                    "application/json");

                var response = await retryPolicy.ExecuteAsync(async () =>
                {
                    var request = new HttpRequestMessage(HttpMethod.Post, targetEndpoint)
                    {
                        Content = payload
                    };
                    return await client.SendAsync(request);
                });

                if (response.IsSuccessStatusCode)
                {
                    _logger?.LogInformation("Successfully sent batch {Batch} with {Count} records", 
                        batchNumber, data.Count);
                    return true;
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    _logger?.LogError("Failed to send batch {Batch}: {StatusCode} - {Content}", 
                        batchNumber, response.StatusCode, 
                        errorContent.Length > 200 ? errorContent.Substring(0, 200) + "..." : errorContent);
                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Failed to send batch {Batch} after retries", batchNumber);
                return false;
            }
        }

        static async Task ExecuteProfileAsync(IConfiguration config)
        {
            try
            {
                var profiles = config.GetSection("MappingProfiles").GetChildren();
                var profileNames = new List<string>();
                
                Console.WriteLine("\nSelect profile:");
                int i = 1;
                foreach (var p in profiles)
                {
                    Console.WriteLine($"{i}. {p.Key}");
                    profileNames.Add(p.Key);
                    i++;
                }

                if (profileNames.Count == 0)
                {
                    Console.WriteLine("No profiles found in configuration.");
                    return;
                }

                Console.Write("\nProfile number: ");
                if (!int.TryParse(Console.ReadLine(), out int choice) || choice < 1 || choice > profileNames.Count)
                {
                    Console.WriteLine("Invalid selection.");
                    _logger?.LogWarning("Invalid profile selection: {Choice}", choice);
                    return;
                }

                var selectedProfile = profileNames[choice - 1];
                _logger?.LogInformation("Selected profile: {Profile}", selectedProfile);

                var profile = config.GetSection($"MappingProfiles:{selectedProfile}");
                
                // التحقق من الحقول المطلوبة
                var targetEndpoint = profile["TargetEndpoint"];
                if (string.IsNullOrEmpty(targetEndpoint))
                {
                    throw new ArgumentException("TargetEndpoint is required in profile configuration");
                }

                var fields = profile.GetSection("Fields").Get<Dictionary<string, string>>();
                if (fields == null || fields.Count == 0)
                {
                    throw new ArgumentException("Fields mapping is required in profile configuration");
                }

                // إعدادات HTTP Client
                using var client = new HttpClient()
                {
                    Timeout = TimeSpan.FromMinutes(5)
                };
                client.DefaultRequestHeaders.Accept.Clear();
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                client.DefaultRequestHeaders.UserAgent.ParseAdd("DataSync/1.0");

                int batchNumber = 1;
                int totalRecords = 0;
                var startTime = DateTime.UtcNow;

                // تحديد مصدر البيانات
                var dbConnectionString = profile["DbConnectionString"];
                var dbTable = profile["DbTable"];
                var sourceEndpoint = profile["SourceEndpoint"];
                var sourceAuthToken = profile["SourceAuthToken"];
                var targetAuthToken = profile["TargetAuthToken"];

                _logger?.LogInformation("Starting data synchronization...");

                if (!string.IsNullOrEmpty(dbConnectionString) && !string.IsNullOrEmpty(dbTable))
                {
                    // مصدر قاعدة البيانات
                    _logger!.LogInformation("Using database source: {Table}", dbTable);
                    
                    await foreach (var batch in FetchDataFromDatabaseAsync(dbConnectionString, dbTable, fields))
                    {
                        var success = await SendDataAsync(client, targetEndpoint, batch, batchNumber, targetAuthToken!);
                        if (!success) break;
                        
                        totalRecords += batch.Count;
                        batchNumber++;
                        
                        // تأخير صغير لتجنب الحمل الزائد
                        await Task.Delay(50);
                    }
                }
                else if (!string.IsNullOrEmpty(sourceEndpoint))
                {
                    // مصدر API
                    _logger!.LogInformation("Using API source: {Endpoint}", sourceEndpoint);
                    
                    var paging = profile.GetSection("Paging");
                    var pageParam = paging["PageParam"] ?? "page";
                    var pageSizeParam = paging["PageSizeParam"] ?? "pageSize";
                    
                    if (!int.TryParse(paging["PageSize"], out int pageSize) || pageSize <= 0)
                        pageSize = 100;

                    await foreach (var batch in FetchDataFromApiAsync(
                        client, sourceEndpoint, pageSize, pageParam, pageSizeParam, fields, sourceAuthToken!))
                    {
                        var success = await SendDataAsync(client, targetEndpoint, batch, batchNumber, targetAuthToken!);
                        if (!success) break;
                        
                        totalRecords += batch.Count;
                        batchNumber++;
                        
                        // تأخير صغير لتجنب الحمل الزائد
                        await Task.Delay(100);
                    }
                }
                else
                {
                    throw new ArgumentException("Profile must define either SourceEndpoint or DbConnectionString/DbTable");
                }

                var duration = DateTime.UtcNow - startTime;
                _logger!.LogInformation("Sync completed. Total records: {TotalRecords}, Duration: {Duration}", 
                    totalRecords, duration);
                
                Console.WriteLine($"\nSync completed: {totalRecords} records in {duration.TotalSeconds:F1} seconds");
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Failed to execute profile");
                Console.WriteLine($"Execution failed: {ex.Message}");
                throw;
            }
        }
    }
}
