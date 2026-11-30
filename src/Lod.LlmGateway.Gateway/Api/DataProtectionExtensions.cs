using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Lod.LlmGateway.Gateway.Api;

public static class DataProtectionExtensions
{
    public static IServiceCollection AddConfiguredDataProtection(this IServiceCollection services, IConfiguration configuration)
    {
        string? applicationName = configuration["DataProtection:ApplicationName"];
        string? keysPath = configuration["DataProtection:KeysPath"];

        if (string.IsNullOrWhiteSpace(applicationName) && string.IsNullOrWhiteSpace(keysPath))
        {
            return services;
        }

        IDataProtectionBuilder dataProtection = services.AddDataProtection();

        if (!string.IsNullOrWhiteSpace(applicationName))
        {
            dataProtection.SetApplicationName(applicationName);
        }

        if (!string.IsNullOrWhiteSpace(keysPath))
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        }

        return services;
    }
}
