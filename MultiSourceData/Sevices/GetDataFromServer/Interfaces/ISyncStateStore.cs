

namespace MultiSourceData.Sevices.GetDataFromServer.Interfaces
{
    public interface ISyncStateStore
    {
        DateTime? GetLastSuccessfulSync(string entityName);
        Task SaveLastSuccessfulSyncAsync(string entityName, DateTime timestamp);
    }
}
