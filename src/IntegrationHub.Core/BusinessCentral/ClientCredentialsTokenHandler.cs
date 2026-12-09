using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Core.BusinessCentral;

/// <summary>
/// Adds a bearer token to every BC request using the OAuth 2.0 client-credentials flow
/// against Microsoft Entra ID. The token is cached and refreshed 5 minutes before expiry.
/// </summary>
public sealed class ClientCredentialsTokenHandler(
    IOptions<BusinessCentralOptions> options,
    IHttpClientFactory httpClientFactory,
    TimeProvider timeProvider) : DelegatingHandler
{
    public const string TokenClientName = "bc-token";
    private const string Scope = "https://api.businesscentral.dynamics.com/.default";
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromMinutes(5);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _token;
    private DateTimeOffset _expiresAt;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetTokenAsync(ct));
        return await base.SendAsync(request, ct);
    }

    private async Task<string> GetTokenAsync(CancellationToken ct)
    {
        if (_token is not null && timeProvider.GetUtcNow() < _expiresAt - RefreshMargin)
            return _token;

        await _lock.WaitAsync(ct);
        try
        {
            if (_token is not null && timeProvider.GetUtcNow() < _expiresAt - RefreshMargin)
                return _token;

            var o = options.Value;
            using var http = httpClientFactory.CreateClient(TokenClientName);
            var url = $"{o.AuthorityHost.TrimEnd('/')}/{o.TenantId}/oauth2/v2.0/token";
            using var body = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = o.ClientId,
                ["client_secret"] = o.ClientSecret,
                ["scope"] = Scope,
            });

            using var response = await http.PostAsync(url, body, ct);
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync(ct);
                throw new BusinessCentralException(
                    $"Token request failed with {(int)response.StatusCode}. Check the app registration. {error}");
            }

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(ct)
                        ?? throw new BusinessCentralException("Empty token response.");
            _token = token.AccessToken;
            _expiresAt = timeProvider.GetUtcNow().AddSeconds(token.ExpiresIn);
            return _token;
        }
        finally
        {
            _lock.Release();
        }
    }

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
