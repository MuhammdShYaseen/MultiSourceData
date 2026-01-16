using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MultiSourceData.DataSources.Interfaces
{
    public interface IDataSource
    {
        bool Supports<TEntity>();
    }
}
