using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MultiSourceData.Services.Interfaces
{
    public interface IFetchDataFromDatabase
    {
        IAsyncEnumerable<List<Dictionary<string, object?>>> FetchDataFromDatabaseAsync
                                                            (string connectionString, string tableName, 
                                                             Dictionary<string, string> fields, int batchSize = 1000);
    }
}
