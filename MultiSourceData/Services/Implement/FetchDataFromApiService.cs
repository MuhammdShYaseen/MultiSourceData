using MultiSourceData.Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MultiSourceData.Services.Implement
{
    public class FetchDataFromApiService : IFetchDataFromApi
    {
        public Task<IAsyncEnumerable<List<Dictionary<string, object?>>>> FetchDataFromApiAsync(HttpClient client, string sourceEndpoint, int pageSize, string pageParam, string pageSizeParam, Dictionary<string, string> fields, string authToken)
        {
            throw new NotImplementedException();
        }
    }
}
