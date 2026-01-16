using Microsoft.Extensions.Configuration;

namespace MultiSourceData.Configuration
{
    public static class LoadConfiguration
    {
        public static IConfiguration LoadProfile(string filePath)
        {
            try
            {
                return new ConfigurationBuilder().AddJsonFile(filePath, optional: false, reloadOnChange: false).Build();
            }
            catch (Exception ex) 
            {
                Console.WriteLine(ex.ToString());
                return null!;
            }
             
        }
    }
}
