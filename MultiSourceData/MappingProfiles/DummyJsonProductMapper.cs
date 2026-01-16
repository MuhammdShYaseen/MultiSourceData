using MultiSourceData.Models.DummyModels;
using MultiSourceData.Models.PayloadModels;
using MultiSourceData.Sevices.GetDataFromServer.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MultiSourceData.MappingProfiles
{
    public class DummyJsonProductMapper : IMapper<DummyJsonProductDto, ProductPayload>
    {
        public ProductPayload Map(DummyJsonProductDto source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            return new ProductPayload
            {
                Id = source.Id!.ToString(),
                Name = source.Title,
                Description = source.Description,
                CategoryId = source.Category, // DummyJSON category is string
                Prices = new List<ProductPricePayload>
                {
                    new ProductPricePayload
                    {
                        Unit = "Piece",
                        Price = source.Price
                    }
                }
            };
        }
    }
}
