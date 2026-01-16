
namespace MultiSourceData.Models.DummyModels
{
    public class DummyJsonProductDto
    {
        public string? Id { get; set; }
        public string Title { get; set; } = default!;
        public string Description { get; set; } = default!;
        public string Category { get; set; } = default!;
        public decimal Price { get; set; }
        public DateTime LastModified { get; set; }
    }
}
