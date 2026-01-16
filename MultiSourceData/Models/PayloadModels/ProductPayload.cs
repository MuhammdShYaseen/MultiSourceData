

namespace MultiSourceData.Models.PayloadModels
{
    public class ProductPayload
    {
        public string Id { get; set; } = default!;
        public string Name { get; set; } = default!;
        public string? Description { get; set; }
        public List<ProductPricePayload> Prices { get; set; } = new();
        public string CategoryId { get; set; } = default!;
    }
}
