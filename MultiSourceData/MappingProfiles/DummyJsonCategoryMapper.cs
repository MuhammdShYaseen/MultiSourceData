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
    public class DummyJsonCategoryMapper : IMapper<DummyJsonCategoryDto, CategoryPayload>
    {
        public CategoryPayload Map(DummyJsonCategoryDto source)
        {
              if (source == null)
                throw new ArgumentNullException(nameof(source));

            return new CategoryPayload
            {
                Id = source.Name.ToLowerInvariant(), // deterministic ID
                Name = source.Name
            };
        }
    }
}
