using Microsoft.Extensions.Configuration;

namespace MultiSourceData.Services.Interfaces
{
    public interface IExecuteProfile
    {
        Task ExecuteProfileAsync(IConfiguration config);
    }
}
