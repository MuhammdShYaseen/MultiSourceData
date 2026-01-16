using MultiSourceData.Sevices.GetDataFromServer.Interfaces;

namespace MultiSourceData.Sevices.GetDataFromServer.Implementaion
{
    public class DataSyncService<TSource, TUnified>
    {
        private readonly IDataSource<TSource> _dataSource;
        private readonly IMapper<TSource, TUnified> _mapper;
        private readonly IApiClient<TUnified> _apiClient;
        private readonly ISyncStateStore _syncStateStore;

        public DataSyncService(IDataSource<TSource> dataSource, IMapper<TSource, TUnified> mapper, IApiClient<TUnified> apiClient, ISyncStateStore syncStateStore)
        {
            _dataSource = dataSource;
            _mapper = mapper;
            _apiClient = apiClient;
            _syncStateStore = syncStateStore;
        }

        public async Task SyncAsync(string entityName, int pageSize = 100)
        {
            if (!_dataSource.SupportsType())
                return;

            var lastSync = _syncStateStore.GetLastSuccessfulSync(entityName);
            var page = 1;
            var hasData = true;

            while (hasData)
            {
                var pageData = (await _dataSource.ReadPageAsync(page, pageSize)).ToList();
                hasData = pageData.Any();

                var filtered = lastSync == null
                    ? pageData
                    : pageData.Where(x =>(x! as dynamic).LastModified > lastSync.Value).ToList();

                if (filtered.Any())
                {
                    var mapped = filtered.Select(_mapper.Map).ToList();
                    await _apiClient.SendAsync(mapped);
                }

                page++;
            }

            await _syncStateStore.SaveLastSuccessfulSyncAsync(entityName, DateTime.UtcNow);
        }
    }
}
