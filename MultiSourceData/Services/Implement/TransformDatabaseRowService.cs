using Microsoft.Data.SqlClient;
using MultiSourceData.Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MultiSourceData.Services.Implement
{
    public class TransformDatabaseRowService : ITransformDatabaseRow
    {
        public Dictionary<string, object?> TransformDatabaseRow(SqlDataReader reader, Dictionary<string, string> fields)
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
                    Console.WriteLine(ex + "Error reading field {Field} from database", kvp.Value);
                    item[kvp.Key] = null;
                }
            }

            return item;
        }
    }
}
