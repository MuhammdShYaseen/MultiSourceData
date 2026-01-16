

namespace MultiSourceData.Sevices.GetDataFromServer.Interfaces
{
    public interface IApiClient<T>
    {
        Task SendAsync(IEnumerable<T> items);
    }
}
