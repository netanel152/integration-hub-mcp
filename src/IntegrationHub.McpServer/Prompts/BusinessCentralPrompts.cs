using System.ComponentModel;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Server;

namespace IntegrationHub.McpServer.Prompts;

/// <summary>
/// Prompts are user-triggered templates (slash commands in most clients) that
/// encode a support workflow so users don't have to write it each time.
/// </summary>
[McpServerPromptType]
public sealed class BusinessCentralPrompts
{
    [McpServerPrompt(Name = "customer_health_check")]
    [Description("Review a customer's open balance and recent orders and flag anything that needs follow-up.")]
    public static ChatMessage CustomerHealthCheck(
        [Description("The customer number, for example 10000.")] string customerNumber) =>
        new(ChatRole.User, $"""
            Review Business Central customer {customerNumber}.

            1. Use get_customer to read the customer record.
            2. Use list_sales_orders with customerNumber={customerNumber} to get recent orders.
            3. Report in this order:
               - Balance due, and whether the customer is blocked (and for what).
               - Open vs released orders, with totals.
               - Anything that needs follow-up: a blocked customer with open orders,
                 a high balance with new orders, or orders open for more than 14 days.
            Keep it under 150 words. Don't invent data that the tools did not return.
            """);

    [McpServerPrompt(Name = "check_order_fulfillment")]
    [Description("Check whether every line of a sales order can be shipped from current inventory.")]
    public static ChatMessage CheckOrderFulfillment(
        [Description("The sales order number, for example S-ORD101001.")] string orderNumber) =>
        new(ChatRole.User, $"""
            Check whether sales order {orderNumber} can be fulfilled.

            1. Use get_sales_order to read the order and its lines.
            2. For each line, call get_item_availability with the line's item number and quantity.
            3. Answer with a table: item, ordered, on hand, can ship, short by.
            4. End with one line: "Ready to ship" or "Blocked by N line(s)".
            """);
}
