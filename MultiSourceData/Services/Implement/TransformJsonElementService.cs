using MultiSourceData.Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace MultiSourceData.Services.Implement
{
    public class TransformJsonElementService : ITransformJsonElement
    {
        public Task<Dictionary<string, object?>> TransformJsonElement(JsonElement element, Dictionary<string, string> fields)
        {
            throw new NotImplementedException();
        }
    }
}
