using System.Text.Json.Serialization;

namespace IntegrationHub.Core.Models;

// Shapes follow the Business Central API v2.0 entities (customers, items, salesOrders).
// Only the fields the MCP tools need are mapped; BC returns more.

public sealed record Customer(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("number")] string Number,
    [property: JsonPropertyName("displayName")] string DisplayName,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("city")] string? City,
    [property: JsonPropertyName("country")] string? Country,
    [property: JsonPropertyName("balanceDue")] decimal BalanceDue,
    [property: JsonPropertyName("blocked")] string? Blocked);

public sealed record Item(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("number")] string Number,
    [property: JsonPropertyName("displayName")] string DisplayName,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("unitPrice")] decimal UnitPrice,
    [property: JsonPropertyName("inventory")] decimal Inventory,
    [property: JsonPropertyName("baseUnitOfMeasureCode")] string? BaseUnitOfMeasureCode);

public sealed record SalesOrderLine(
    [property: JsonPropertyName("sequence")] int Sequence,
    [property: JsonPropertyName("lineObjectNumber")] string ItemNumber,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("quantity")] decimal Quantity,
    [property: JsonPropertyName("unitPrice")] decimal UnitPrice,
    [property: JsonPropertyName("amountIncludingTax")] decimal AmountIncludingTax);

public sealed record SalesOrder(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("number")] string Number,
    [property: JsonPropertyName("orderDate")] DateOnly OrderDate,
    [property: JsonPropertyName("customerNumber")] string CustomerNumber,
    [property: JsonPropertyName("customerName")] string CustomerName,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("currencyCode")] string? CurrencyCode,
    [property: JsonPropertyName("totalAmountIncludingTax")] decimal TotalAmountIncludingTax,
    [property: JsonPropertyName("salesOrderLines")] IReadOnlyList<SalesOrderLine>? Lines = null);

/// <summary>Standard OData collection envelope returned by BC list endpoints.</summary>
public sealed record ODataCollection<T>(
    [property: JsonPropertyName("value")] IReadOnlyList<T> Value,
    [property: JsonPropertyName("@odata.nextLink")] string? NextLink = null);
