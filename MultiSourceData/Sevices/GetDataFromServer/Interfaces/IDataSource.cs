using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MultiSourceData.Sevices.GetDataFromServer.Interfaces
{
    public interface IDataSource<T>
    {
        Task<IEnumerable<T>> ReadPageAsync(int page, int pageSize);
        bool SupportsType();
    }
}
