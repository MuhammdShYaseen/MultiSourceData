using MultiSourceData.DataSources.Interfaces;
using MultiSourceData.Models.DummyModels;
using System.Net.Http.Json;

namespace MultiSourceData.DataSources.Implement
{
    public class DummyJsonDataSource : IDataSource, IDataSourceReader<DummyJsonProductDto>, IDataSourceReader<DummyJsonCategoryDto>
    {
        private readonly HttpClient _httpClient;
        public DummyJsonDataSource(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }
        

        public bool Supports<TEntity>()
        => this is IDataSourceReader<TEntity>;

        public async Task<IReadOnlyList<DummyJsonProductDto>> ReadPageAsync(
        int page,
        int pageSize)
        {
            var skip = (page - 1) * pageSize;

            var response = await _httpClient.GetFromJsonAsync<DummyJsonProductsResponse>( $"/products?limit={pageSize}&skip={skip}");

            return response?.Products ?? [];
        }
        private class DummyJsonProductsResponse
        {
            public List<DummyJsonProductDto> Products { get; set; } = [];
        }

        async Task<IReadOnlyList<DummyJsonCategoryDto>>IDataSourceReader<DummyJsonCategoryDto>.ReadPageAsync(int page, int pageSize)
        {
            var products = await ReadPageAsync(page, pageSize);

            return products
                .Select(p => p.Category)
                .Distinct()
                .Select(c => new DummyJsonCategoryDto
                {
                    Name = c
                }) .ToList();
        }
    }
}

