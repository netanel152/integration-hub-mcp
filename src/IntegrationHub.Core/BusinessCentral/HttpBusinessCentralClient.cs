using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using IntegrationHub.Core.Models;
using Microsoft.Extensions.Options;
using Polly;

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

    public Task<int> CountItemsAsync(CancellationToken ct = default) => CountAsync("items", ct);

    public async IAsyncEnumerable<IReadOnlyList<Item>> ListItemPagesAsync(
        int pageSize, [EnumeratorCancellation] CancellationToken ct = default)
    {
        // Without $select BC returns every field, including ones added by extensions. Keep in sync with Item.
        var url = $"{CompanyPath}/items?$select=id,number,displayName,type,unitPrice,inventory,baseUnitOfMeasureCode";
        while (!string.IsNullOrEmpty(url))
        {
            var page = await SendAsync<ODataCollection<Item>>(url, ct, maxPageSize: Clamp(pageSize));
            if (page.Value.Count > 0)
                yield return page.Value;
            url = page.NextLink;
            // Every request carries the bearer token, so never follow a link to another server.
            if (url is not null && Origin(new Uri(http.BaseAddress!, url)) != Origin(http.BaseAddress!))
                throw new BusinessCentralException("Business Central returned a next page link to a different server.");
        }
    }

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
        var url = $"{CompanyPath}/{entity}/$count";
        using var response = await GetAsync(url, ct);
        await EnsureSuccessAsync(response, url, ct);
        return int.Parse(await response.Content.ReadAsStringAsync(ct));
    }

    private async Task<IReadOnlyList<T>> GetListAsync<T>(string relative, CancellationToken ct) =>
        (await SendAsync<ODataCollection<T>>($"{CompanyPath}/{relative}", ct)).Value;

    private async Task<T> SendAsync<T>(string url, CancellationToken ct, int? maxPageSize = null)
    {
        using var response = await GetAsync(url, ct, maxPageSize);
        await EnsureSuccessAsync(response, url, ct);
        return await response.Content.ReadFromJsonAsync<T>(ct)
               ?? throw new BusinessCentralException($"Empty response from {url}");
    }

    private async Task<HttpResponseMessage> GetAsync(string url, CancellationToken ct, int? maxPageSize = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (maxPageSize is not null)
            request.Headers.Add("Prefer", $"odata.maxpagesize={maxPageSize}");

        try
        {
            return await http.SendAsync(request, ct);
        }
        // ExecutionRejectedException: the resilience pipeline timed out or its circuit is open.
        catch (Exception ex) when (ex is HttpRequestException or ExecutionRejectedException)
        {
            throw new BusinessCentralException($"Could not reach Business Central: {ex.Message}", ex);
        }
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string url, CancellationToken ct)
    {
        if (response.StatusCode == HttpStatusCode.NotFound)
            throw new BusinessCentralException($"Not found in Business Central: {url}");
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new BusinessCentralException(
                $"Business Central returned {(int)response.StatusCode} for {url}: {Truncate(body, 500)}");
        }
    }

    /// <summary>OData string literals escape a single quote by doubling it.</summary>
    internal static string ODataEscape(string value) => Uri.EscapeDataString(value.Replace("'", "''"));

    private static string Origin(Uri uri) => uri.GetLeftPart(UriPartial.Authority);

    private static int Clamp(int top) => Math.Clamp(top, 1, 100);

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "...";

    private sealed record CompanyDto(
        [property: System.Text.Json.Serialization.JsonPropertyName("name")] string Name,
        [property: System.Text.Json.Serialization.JsonPropertyName("displayName")] string? DisplayName);
}
