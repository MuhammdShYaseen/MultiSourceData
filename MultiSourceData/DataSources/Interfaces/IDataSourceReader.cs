using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MultiSourceData.DataSources.Interfaces
{
    public interface IDataSourceReader<TEntity>
    {
        Task<IReadOnlyList<TEntity>> ReadPageAsync(int page, int pageSize);
    }
}
