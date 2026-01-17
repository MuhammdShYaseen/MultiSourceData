using Microsoft.Data.SqlClient;
using MultiSourceData.Services.Interfaces;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MultiSourceData.Services.Implement
{
    public class FetchDataFromDatabaseServices : IFetchDataFromDatabase
    {
        private static readonly ConcurrentDictionary<string, bool> _seenIds = new();
        private readonly IValidSqlIdentifier _validSql;
        private readonly ITransformDatabaseRow _dataTrans;
        public FetchDataFromDatabaseServices(IValidSqlIdentifier validSqlIdentifier, ITransformDatabaseRow dataTrans)
        {
            _validSql = validSqlIdentifier;
            _dataTrans = dataTrans;
        }

        public async IAsyncEnumerable<List<Dictionary<string, object?>>> FetchDataFromDatabaseAsync(string connectionString, string tableName, Dictionary<string, string> fields, int batchSize = 1000)
        {
            if (batchSize <= 0) batchSize = 1000;

            // التحقق من أسماء الجدول والحقول لمنع SQL Injection
            if (!_validSql.IsValidSqlIdentifier(tableName))
                throw new ArgumentException($"Invalid table name: {tableName}");

            foreach (var field in fields.Values)
            {
                if (!_validSql.IsValidSqlIdentifier(field))
                    throw new ArgumentException($"Invalid field name: {field}");
            }

            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();

            var selectColumns = string.Join(", ", fields.Values.Select(f => $"[{f}]"));
            var commandText = $"SELECT {selectColumns} FROM [{tableName}]";

            await using var command = new SqlCommand(commandText, connection);
            await using var reader = await command.ExecuteReaderAsync();

            var batch = new List<Dictionary<string, object?>>();
            int recordCount = 0;

            while (await reader.ReadAsync())
            {
                var item = _dataTrans.TransformDatabaseRow(reader, fields);

                // Skip duplicates using Id
                if (item.TryGetValue("Id", out var idValue) && idValue != null)
                {
                    var idString = idValue.ToString();
                    if (!_seenIds.TryAdd(idString!, true))
                    {
                        continue;
                    }
                }

                batch.Add(item);
                recordCount++;

                if (batch.Count >= batchSize)
                {
                    yield return batch;
                    batch = new List<Dictionary<string, object?>>();
                }
            }
        }
    }
}
