using IntegrationHub.Core.Models;

namespace IntegrationHub.Core.BusinessCentral;

/// <summary>
/// The read surface of Business Central that the MCP server exposes.
/// Two implementations: <see cref="HttpBusinessCentralClient"/> for a real tenant,
/// <see cref="MockBusinessCentralClient"/> so the server runs with no tenant at all.
/// </summary>
public interface IBusinessCentralClient
{
    Task<IReadOnlyList<Customer>> SearchCustomersAsync(string? nameContains, int top, CancellationToken ct = default);
    Task<Customer?> GetCustomerAsync(string customerNumber, CancellationToken ct = default);

    Task<IReadOnlyList<Item>> SearchItemsAsync(string? nameContains, int top, CancellationToken ct = default);
    Task<int> CountItemsAsync(CancellationToken ct = default);
    IAsyncEnumerable<IReadOnlyList<Item>> ListItemPagesAsync(int pageSize, CancellationToken ct = default);
    Task<Item?> GetItemAsync(string itemNumber, CancellationToken ct = default);

    Task<IReadOnlyList<SalesOrder>> ListSalesOrdersAsync(string? customerNumber, string? status, int top, CancellationToken ct = default);
    Task<SalesOrder?> GetSalesOrderAsync(string orderNumber, CancellationToken ct = default);

    /// <summary>Company-level info for the company://info resource.</summary>
    Task<CompanyInfo> GetCompanyInfoAsync(CancellationToken ct = default);
}

public sealed record CompanyInfo(string Name, string Environment, string Mode, int CustomerCount, int ItemCount);
