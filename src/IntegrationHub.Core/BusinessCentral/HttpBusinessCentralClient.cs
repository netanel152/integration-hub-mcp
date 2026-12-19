using System.Net;
using System.Net.Http.Json;
using IntegrationHub.Core.Models;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Core.BusinessCentral;

/// <summary>
/// Talks to the Business Central API v2.0 over OData.
/// Auth is added by <see cref="ClientCredentialsTokenHandler"/>; retries and timeouts
/// come from the resilience pipeline registered on the HttpClient.
/// </summary>
public sealed class HttpBusinessCentralClient(HttpClient http, IOptions<BusinessCentralOptions> options)
    : IBusinessCentralClient
{
    private readonly BusinessCentralOptions _o = options.Value;

    private string CompanyPath =>
        $"{_o.TenantId}/{_o.Environment}/api/v2.0/companies({_o.CompanyId})";

    public async Task<IReadOnlyList<Customer>> SearchCustomersAsync(string? nameContains, int top, CancellationToken ct = default)
    {
        var filter = string.IsNullOrWhiteSpace(nameContains)
            ? ""
            : $"&$filter=contains(displayName,'{ODataEscape(nameContains)}')";
        return await GetListAsync<Customer>($"customers?$top={Clamp(top)}{filter}", ct);
    }

    public async Task<Customer?> GetCustomerAsync(string customerNumber, CancellationToken ct = default) =>
        (await GetListAsync<Customer>($"customers?$filter=number eq '{ODataEscape(customerNumber)}'", ct))
        .FirstOrDefault();

    public async Task<IReadOnlyList<Item>> SearchItemsAsync(string? nameContains, int top, CancellationToken ct = default)
    {
        var filter = string.IsNullOrWhiteSpace(nameContains)
            ? ""
            : $"&$filter=contains(displayName,'{ODataEscape(nameContains)}')";
        return await GetListAsync<Item>($"items?$top={Clamp(top)}{filter}", ct);
    }

    public Task<int> CountItemsAsync(CancellationToken ct = default) =>
        throw new NotImplementedException();

    public Task<IReadOnlyList<Item>> ListItemsPageAsync(int skip, int top, CancellationToken ct = default) =>
        throw new NotImplementedException();

    public async Task<Item?> GetItemAsync(string itemNumber, CancellationToken ct = default) =>
        (await GetListAsync<Item>($"items?$filter=number eq '{ODataEscape(itemNumber)}'", ct))
        .FirstOrDefault();

    public async Task<IReadOnlyList<SalesOrder>> ListSalesOrdersAsync(string? customerNumber, string? status, int top, CancellationToken ct = default)
    {
        var filters = new List<string>();
        if (!string.IsNullOrWhiteSpace(customerNumber)) filters.Add($"customerNumber eq '{ODataEscape(customerNumber)}'");
        if (!string.IsNullOrWhiteSpace(status)) filters.Add($"status eq '{ODataEscape(status)}'");
        var filter = filters.Count == 0 ? "" : "&$filter=" + string.Join(" and ", filters);
        return await GetListAsync<SalesOrder>($"salesOrders?$top={Clamp(top)}&$orderby=orderDate desc{filter}", ct);
    }

    public async Task<SalesOrder?> GetSalesOrderAsync(string orderNumber, CancellationToken ct = default) =>
        (await GetListAsync<SalesOrder>(
            $"salesOrders?$filter=number eq '{ODataEscape(orderNumber)}'&$expand=salesOrderLines", ct))
        .FirstOrDefault();

    public async Task<CompanyInfo> GetCompanyInfoAsync(CancellationToken ct = default)
    {
        var url = $"{_o.TenantId}/{_o.Environment}/api/v2.0/companies({_o.CompanyId})";
        var company = await SendAsync<CompanyDto>(url, ct);
        // $count is cheap on BC and avoids pulling whole tables.
        var customers = await CountAsync("customers", ct);
        var items = await CountAsync("items", ct);
        return new CompanyInfo(company.DisplayName ?? company.Name, _o.Environment, "Live", customers, items);
    }

    private async Task<int> CountAsync(string entity, CancellationToken ct)
    {
        // $count returns a bare number as text/plain, not JSON.
        using var response = await http.GetAsync($"{CompanyPath}/{entity}/$count", ct);
        response.EnsureSuccessStatusCode();
        return int.Parse(await response.Content.ReadAsStringAsync(ct));
    }

    private async Task<IReadOnlyList<T>> GetListAsync<T>(string relative, CancellationToken ct) =>
        (await SendAsync<ODataCollection<T>>($"{CompanyPath}/{relative}", ct)).Value;

    private async Task<T> SendAsync<T>(string relativeUrl, CancellationToken ct)
    {
        using var response = await http.GetAsync(relativeUrl, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new BusinessCentralException($"Not found in Business Central: {relativeUrl}");
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new BusinessCentralException(
                $"Business Central returned {(int)response.StatusCode} for {relativeUrl}: {Truncate(body, 500)}");
        }

        return await response.Content.ReadFromJsonAsync<T>(ct)
               ?? throw new BusinessCentralException($"Empty response from {relativeUrl}");
    }

    /// <summary>OData string literals escape a single quote by doubling it.</summary>
    internal static string ODataEscape(string value) => Uri.EscapeDataString(value.Replace("'", "''"));

    private static int Clamp(int top) => Math.Clamp(top, 1, 100);

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "...";

    private sealed record CompanyDto(
        [property: System.Text.Json.Serialization.JsonPropertyName("name")] string Name,
        [property: System.Text.Json.Serialization.JsonPropertyName("displayName")] string? DisplayName);
}
