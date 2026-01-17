using MultiSourceData.Services.Interfaces;


namespace MultiSourceData.Services.Implement
{
    public class SendDataService : ISendData
    {
        public Task<bool> SendDataAsync(HttpClient client, string targetEndpoint, List<Dictionary<string, object?>> data, int batchNumber, string authToken)
        {
            throw new NotImplementedException();
        }
    }
}
