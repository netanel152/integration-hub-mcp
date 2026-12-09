using System.ComponentModel;
using System.Text.Json;
using IntegrationHub.Core.BusinessCentral;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace IntegrationHub.McpServer.Resources;

/// <summary>
/// Resources are data the client (not the model) decides to attach as context,
/// e.g. an "@customer" mention in a chat UI. Tools are for things the model decides to do.
/// </summary>
[McpServerResourceType]
public sealed class BusinessCentralResources(IBusinessCentralClient bc)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    [McpServerResource(UriTemplate = "bc://company", Name = "Company info", MimeType = "application/json")]
    [Description("The connected Business Central company: name, environment, mode (Mock or Live) and record counts.")]
    public async Task<string> Company(CancellationToken ct) =>
        JsonSerializer.Serialize(await bc.GetCompanyInfoAsync(ct), Json);

    [McpServerResource(UriTemplate = "bc://customers/{customerNumber}", Name = "Customer", MimeType = "application/json")]
    [Description("One customer record by customer number.")]
    public async Task<ResourceContents> Customer(string customerNumber, CancellationToken ct)
    {
        var customer = await bc.GetCustomerAsync(customerNumber, ct)
                       ?? throw new McpException($"Customer {customerNumber} not found.");
        return new TextResourceContents
        {
            Uri = $"bc://customers/{customerNumber}",
            MimeType = "application/json",
            Text = JsonSerializer.Serialize(customer, Json),
        };
    }

    [McpServerResource(UriTemplate = "bc://sales-orders/{orderNumber}", Name = "Sales order", MimeType = "application/json")]
    [Description("One sales order with its lines, by order number.")]
    public async Task<ResourceContents> SalesOrder(string orderNumber, CancellationToken ct)
    {
        var order = await bc.GetSalesOrderAsync(orderNumber, ct)
                    ?? throw new McpException($"Sales order {orderNumber} not found.");
        return new TextResourceContents
        {
            Uri = $"bc://sales-orders/{orderNumber}",
            MimeType = "application/json",
            Text = JsonSerializer.Serialize(order, Json),
        };
    }
}
