using IntegrationHub.Core.BusinessCentral;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Core;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Business Central client: the in-memory mock by default,
    /// or the live OData client (OAuth + resilience pipeline) when Mode is "Live".
    /// </summary>
    public static IServiceCollection AddBusinessCentral(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(BusinessCentralOptions.SectionName);
        services.Configure<BusinessCentralOptions>(section);

        var options = section.Get<BusinessCentralOptions>() ?? new BusinessCentralOptions();
        options.Validate();

        if (!options.IsLive)
        {
            services.AddSingleton<IBusinessCentralClient, MockBusinessCentralClient>();
            return services;
        }

        services.AddSingleton(TimeProvider.System);
        services.AddHttpClient(ClientCredentialsTokenHandler.TokenClientName);
        services.AddSingleton<ClientCredentialsTokenHandler>();

        services.AddHttpClient<IBusinessCentralClient, HttpBusinessCentralClient>((sp, http) =>
            {
                var o = sp.GetRequiredService<IOptions<BusinessCentralOptions>>().Value;
                http.BaseAddress = new Uri(o.ApiBaseUrl.TrimEnd('/') + "/");
                http.DefaultRequestHeaders.Add("Accept", "application/json");
            })
            // Singleton handler so the cached token survives handler rotation.
            .AddHttpMessageHandler(sp => sp.GetRequiredService<ClientCredentialsTokenHandler>())
            // Retries with backoff on 429/5xx, circuit breaker and timeouts.
            .AddStandardResilienceHandler();

        return services;
    }
}
