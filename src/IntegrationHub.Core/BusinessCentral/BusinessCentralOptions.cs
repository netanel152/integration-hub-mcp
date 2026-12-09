namespace IntegrationHub.Core.BusinessCentral;

public sealed class BusinessCentralOptions
{
    public const string SectionName = "BusinessCentral";

    /// <summary>"Mock" (default, no tenant needed) or "Live".</summary>
    public string Mode { get; set; } = "Mock";

    public string TenantId { get; set; } = "";
    public string Environment { get; set; } = "sandbox";
    public string CompanyId { get; set; } = "";

    // App registration for the OAuth 2.0 client-credentials flow (service-to-service).
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";

    public string ApiBaseUrl { get; set; } = "https://api.businesscentral.dynamics.com/v2.0";
    public string AuthorityHost { get; set; } = "https://login.microsoftonline.com";

    public bool IsLive => string.Equals(Mode, "Live", StringComparison.OrdinalIgnoreCase);

    public void Validate()
    {
        if (!IsLive) return;
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(TenantId)) missing.Add(nameof(TenantId));
        if (string.IsNullOrWhiteSpace(CompanyId)) missing.Add(nameof(CompanyId));
        if (string.IsNullOrWhiteSpace(ClientId)) missing.Add(nameof(ClientId));
        if (string.IsNullOrWhiteSpace(ClientSecret)) missing.Add(nameof(ClientSecret));
        if (missing.Count > 0)
            throw new InvalidOperationException(
                $"BusinessCentral:Mode is Live but these settings are empty: {string.Join(", ", missing)}");
    }
}
