using System.ComponentModel;
using IntegrationHub.Core.BusinessCentral;
using IntegrationHub.Core.Models;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace IntegrationHub.McpServer.Tools;

/// <summary>
/// Read-only tools over Business Central. Every tool is marked ReadOnly so clients
/// can auto-approve them; write tools (if added later) must not be.
/// </summary>
[McpServerToolType]
public sealed class BusinessCentralTools(IBusinessCentralClient bc)
{
    [McpServerTool(Name = "search_customers", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description("Search Business Central customers by part of their name. Returns number, name, city, balance due and blocked status.")]
    public async Task<IReadOnlyList<Customer>> SearchCustomers(
        [Description("Text the customer name must contain. Leave empty to list customers.")] string? nameContains = null,
        [Description("Maximum results, 1 to 100.")] int top = 20,
        CancellationToken ct = default) =>
        await Guard(() => bc.SearchCustomersAsync(nameContains, top, ct));

    [McpServerTool(Name = "get_customer", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description("Get one Business Central customer by customer number, for example 10000.")]
    public async Task<Customer> GetCustomer(
        [Description("The customer number.")] string customerNumber,
        CancellationToken ct = default) =>
        await Guard(() => bc.GetCustomerAsync(customerNumber, ct))
        ?? throw new McpException($"Customer {customerNumber} not found.");

    [McpServerTool(Name = "search_items", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description("Search Business Central items by part of their name. Returns number, name, unit price and inventory on hand.")]
    public async Task<IReadOnlyList<Item>> SearchItems(
        [Description("Text the item name must contain. Leave empty to list items.")] string? nameContains = null,
        [Description("Maximum results, 1 to 100.")] int top = 20,
        CancellationToken ct = default) =>
        await Guard(() => bc.SearchItemsAsync(nameContains, top, ct));

    [McpServerTool(Name = "sync_items", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description("Read the full Business Central item list page by page, reporting progress after each page. Returns how many items and pages were read, not the items themselves.")]
    public async Task<SyncItemsResult> SyncItems(
    IProgress<ProgressNotificationValue> progress,
    [Description("Items per page, 1 to 100.")] int pageSize = 100,
    CancellationToken ct = default)
    {
        var total = await Guard(() => bc.CountItemsAsync(ct));
        var synced = 0;
        var pages = 0;

        return await Guard(async () =>
        {
            await foreach (var page in bc.ListItemPagesAsync(pageSize, ct))
            {
                synced += page.Count;
                pages++;

                progress.Report(new ProgressNotificationValue
                {
                    Progress = synced,
                    Total = Math.Max(total, synced),
                    Message = $"Page {pages}: {synced} items read",
                });
            }

            return new SyncItemsResult(synced, pages);
        });
    }

    [McpServerTool(Name = "get_item_availability", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description("Check whether a quantity of an item can be shipped from current inventory.")]
    public async Task<ItemAvailability> GetItemAvailability(
        [Description("The item number, for example 1896-S.")] string itemNumber,
        [Description("Quantity the customer wants.")] decimal requestedQuantity,
        CancellationToken ct = default)
    {
        var item = await Guard(() => bc.GetItemAsync(itemNumber, ct))
                   ?? throw new McpException($"Item {itemNumber} not found.");
        var shortBy = Math.Max(0, requestedQuantity - item.Inventory);
        return new ItemAvailability(item.Number, item.DisplayName, item.Inventory, requestedQuantity, shortBy == 0, shortBy);
    }

    [McpServerTool(Name = "list_sales_orders", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description("List Business Central sales orders, newest first. Filter by customer number and/or status (Draft, In Review, Open, Released).")]
    public async Task<IReadOnlyList<SalesOrder>> ListSalesOrders(
        [Description("Only orders for this customer number.")] string? customerNumber = null,
        [Description("Only orders with this status.")] string? status = null,
        [Description("Maximum results, 1 to 100.")] int top = 20,
        CancellationToken ct = default) =>
        await Guard(() => bc.ListSalesOrdersAsync(customerNumber, status, top, ct));

    [McpServerTool(Name = "get_sales_order", ReadOnly = true, Idempotent = true, UseStructuredContent = true)]
    [Description("Get one sales order with its lines, by order number, for example S-ORD101001.")]
    public async Task<SalesOrder> GetSalesOrder(
        [Description("The sales order number.")] string orderNumber,
        CancellationToken ct = default) =>
        await Guard(() => bc.GetSalesOrderAsync(orderNumber, ct))
        ?? throw new McpException($"Sales order {orderNumber} not found.");

    /// <summary>
    /// Turns BC failures into McpException so the model sees a clear tool error
    /// instead of a generic "an error occurred".
    /// </summary>
    private static async Task<T> Guard<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (BusinessCentralException ex)
        {
            throw new McpException(ex.Message, ex);
        }
    }
}

public sealed record ItemAvailability(
    string ItemNumber,
    string DisplayName,
    decimal Inventory,
    decimal RequestedQuantity,
    bool CanShip,
    decimal ShortBy);

public sealed record SyncItemsResult(int ItemCount, int PageCount);
