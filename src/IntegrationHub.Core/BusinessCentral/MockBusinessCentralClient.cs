using IntegrationHub.Core.Models;

namespace IntegrationHub.Core.BusinessCentral;

/// <summary>
/// In-memory stand-in for Business Central, seeded with data shaped like the
/// CRONUS demo company. Lets anyone clone the repo and run the server with no tenant.
/// </summary>
public sealed class MockBusinessCentralClient : IBusinessCentralClient
{
    private static readonly Customer[] Customers =
    [
        new(G(1), "10000", "Adatum Corporation", "robert.townes@contoso.com", "Atlanta", "US", 18_342.50m, ""),
        new(G(2), "20000", "Trey Research", "helen.ray@contoso.com", "Chicago", "US", 0m, ""),
        new(G(3), "30000", "School of Fine Art", "meagan.bond@contoso.com", "Miami", "US", 4_210.00m, ""),
        new(G(4), "40000", "Alpine Ski House", "ian.deberry@contoso.com", "Atlanta", "US", 9_875.25m, ""),
        new(G(5), "50000", "Relecloud", "jesse.homer@contoso.com", "Miami", "US", 0m, "Ship"),
    ];

    private static readonly Item[] Items =
    [
        new(G(101), "1896-S", "ATHENS Desk", "Inventory", 1_000.80m, 12, "PCS"),
        new(G(102), "1900-S", "PARIS Guest Chair, black", "Inventory", 192.80m, 40, "PCS"),
        new(G(103), "1906-S", "ATHENS Mobile Pedestal", "Inventory", 281.40m, 0, "PCS"),
        new(G(104), "1908-S", "LONDON Swivel Chair, blue", "Inventory", 190.10m, 25, "PCS"),
        new(G(105), "1920-S", "ANTWERP Conference Table", "Inventory", 649.40m, 6, "PCS"),
        new(G(106), "1928-S", "AMSTERDAM Lamp", "Inventory", 54.90m, 150, "PCS"),
        new(G(107), "1936-S", "BERLIN Guest Chair, yellow", "Inventory", 192.80m, 3, "PCS"),
    ];

    private static readonly SalesOrder[] Orders =
    [
        Order(201, "S-ORD101001", new DateOnly(2026, 11, 2), Customers[0], "Open",
            Line(10000, Items[0], 2), Line(20000, Items[1], 4)),
        Order(202, "S-ORD101002", new DateOnly(2026, 11, 9), Customers[2], "Released",
            Line(10000, Items[4], 1), Line(20000, Items[5], 10)),
        Order(203, "S-ORD101003", new DateOnly(2026, 11, 20), Customers[3], "Open",
            Line(10000, Items[3], 6)),
        Order(204, "S-ORD101004", new DateOnly(2026, 12, 1), Customers[0], "Released",
            Line(10000, Items[6], 8), Line(20000, Items[2], 2)),
    ];

    public Task<IReadOnlyList<Customer>> SearchCustomersAsync(string? nameContains, int top, CancellationToken ct = default) =>
        Result(Customers.Where(c => Matches(c.DisplayName, nameContains)).Take(Clamp(top)));

    public Task<Customer?> GetCustomerAsync(string customerNumber, CancellationToken ct = default) =>
        Task.FromResult(Customers.FirstOrDefault(c => c.Number == customerNumber));

    public Task<IReadOnlyList<Item>> SearchItemsAsync(string? nameContains, int top, CancellationToken ct = default) =>
        Result(Items.Where(i => Matches(i.DisplayName, nameContains)).Take(Clamp(top)));

    public Task<int> CountItemsAsync(CancellationToken ct = default) =>
        Task.FromResult(Items.Length);

    public Task<IReadOnlyList<Item>> ListItemsPageAsync(int skip, int top, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        return Result(Items
            .OrderBy(i => i.Number, StringComparer.Ordinal)
            .Skip(skip)
            .Take(Clamp(top)));
    }

    public Task<Item?> GetItemAsync(string itemNumber, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(i => i.Number == itemNumber));

    public Task<IReadOnlyList<SalesOrder>> ListSalesOrdersAsync(string? customerNumber, string? status, int top, CancellationToken ct = default) =>
        Result(Orders
            .Where(o => string.IsNullOrWhiteSpace(customerNumber) || o.CustomerNumber == customerNumber)
            .Where(o => string.IsNullOrWhiteSpace(status) || o.Status.Equals(status, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(o => o.OrderDate)
            .Select(o => o with { Lines = null })
            .Take(Clamp(top)));

    public Task<SalesOrder?> GetSalesOrderAsync(string orderNumber, CancellationToken ct = default) =>
        Task.FromResult(Orders.FirstOrDefault(o => o.Number == orderNumber));

    public Task<CompanyInfo> GetCompanyInfoAsync(CancellationToken ct = default) =>
        Task.FromResult(new CompanyInfo("CRONUS USA, Inc. (mock)", "mock", "Mock", Customers.Length, Items.Length));

    private static Task<IReadOnlyList<T>> Result<T>(IEnumerable<T> items) =>
        Task.FromResult<IReadOnlyList<T>>(items.ToList());

    private static bool Matches(string value, string? contains) =>
        string.IsNullOrWhiteSpace(contains) || value.Contains(contains, StringComparison.OrdinalIgnoreCase);

    private static int Clamp(int top) => Math.Clamp(top, 1, 100);

    private static Guid G(int n) => new($"00000000-0000-0000-0000-{n:D12}");

    private static SalesOrderLine Line(int seq, Item item, decimal qty) =>
        new(seq, item.Number, item.DisplayName, qty, item.UnitPrice, Math.Round(qty * item.UnitPrice * 1.08m, 2));

    private static SalesOrder Order(int id, string number, DateOnly date, Customer c, string status, params SalesOrderLine[] lines) =>
        new(G(id), number, date, c.Number, c.DisplayName, status, "USD", lines.Sum(l => l.AmountIncludingTax), lines);
}
