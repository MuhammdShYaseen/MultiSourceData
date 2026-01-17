

namespace MultiSourceData.Services.Interfaces
{
    public interface ISendData
    {
        Task<bool> SendDataAsync(HttpClient client, string targetEndpoint, List<Dictionary<string, object?>> data, int batchNumber, string authToken = null!);
    }
}
