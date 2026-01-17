using Microsoft.Data.SqlClient;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MultiSourceData.Services.Interfaces
{
    public interface ITransformDatabaseRow
    {
        Dictionary<string, object?> TransformDatabaseRow(SqlDataReader reader, Dictionary<string, string> fields);
    }
}
