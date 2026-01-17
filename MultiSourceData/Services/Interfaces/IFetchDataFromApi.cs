

namespace MultiSourceData.Services.Interfaces
{
    public interface IFetchDataFromApi
    {
       Task <IAsyncEnumerable<List<Dictionary<string, object?>>>> FetchDataFromApiAsync(
            HttpClient client,
            string sourceEndpoint,
            int pageSize,
            string pageParam,
            string pageSizeParam,
            Dictionary<string, string> fields,
            string authToken = null!);
    }
}
