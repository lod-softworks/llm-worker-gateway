using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Lod.LlmGateway.Gateway.Api;

public static class DataProtectionExtensions
{
    public static IServiceCollection AddConfiguredDataProtection(this IServiceCollection services, IConfiguration configuration, string applicationName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationName);

        IDataProtectionBuilder dataProtection = services.AddDataProtection().SetApplicationName(applicationName);
        string? keysPath = configuration["DataProtection:KeysPath"];

        if (!string.IsNullOrWhiteSpace(keysPath))
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        }

        return services;
    }
}
