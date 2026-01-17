using System.Text.Json;


namespace MultiSourceData.Services.Interfaces
{
    public interface ITransformJsonElement
    {
        Task<Dictionary<string, object?>> TransformJsonElement(JsonElement element, Dictionary<string, string> fields);
    }
}
