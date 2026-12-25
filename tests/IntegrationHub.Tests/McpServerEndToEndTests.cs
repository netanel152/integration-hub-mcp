using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Microsoft.AspNetCore.Mvc.Testing;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace IntegrationHub.Tests;

/// <summary>
/// Runs the real server in-process (mock BC mode) and talks to it with the official
/// MCP client over Streamable HTTP, the same way Claude or any other client would.
/// </summary>
public sealed class McpServerEndToEndTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private async Task<McpClient> ConnectAsync()
    {
        var http = factory.CreateClient();
        var transport = new HttpClientTransport(
            new HttpClientTransportOptions
            {
                Endpoint = new Uri(http.BaseAddress!, "/mcp"),
                TransportMode = HttpTransportMode.StreamableHttp,
            },
            http);
        return await McpClient.CreateAsync(transport, cancellationToken: TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Lists_all_tools_and_marks_them_read_only()
    {
        await using var client = await ConnectAsync();

        var tools = await client.ListToolsAsync(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(
            ["get_customer", "get_item_availability", "get_sales_order", "list_sales_orders", "search_customers", "search_items", "sync_items"],
            tools.Select(t => t.Name).Order());
        Assert.All(tools, t => Assert.True(t.ProtocolTool.Annotations?.ReadOnlyHint));
    }

    [Fact]
    public async Task Search_customers_filters_by_name()
    {
        await using var client = await ConnectAsync();

        var result = await client.CallToolAsync(
            "search_customers",
            new Dictionary<string, object?> { ["nameContains"] = "ski" },
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotEqual(true, result.IsError);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.Contains("Alpine Ski House", text);
        Assert.DoesNotContain("Adatum", text);
    }

    [Fact]
    public async Task Item_availability_reports_shortage()
    {
        await using var client = await ConnectAsync();

        var result = await client.CallToolAsync(
            "get_item_availability",
            new Dictionary<string, object?> { ["itemNumber"] = "1936-S", ["requestedQuantity"] = 8 },
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.NotNull(result.StructuredContent);
        var json = result.StructuredContent.Value;
        Assert.False(json.GetProperty("canShip").GetBoolean());
        Assert.Equal(5, json.GetProperty("shortBy").GetDecimal());
    }

    [Fact]
    public async Task Sync_items_reports_progress_after_each_page()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var client = await ConnectAsync();

        // CallToolAsync also has an IProgress parameter, but it stops listening as soon as the
        // response arrives. The mock is fast enough for late notifications to be dropped, so
        // this test sends its own token and keeps its handler registered until all have arrived.
        const string token = "sync-test";
        var reports = Channel.CreateUnbounded<ProgressNotificationParams>();
        await using var handler = client.RegisterNotificationHandler(
            NotificationMethods.ProgressNotification,
            (notification, _) =>
            {
                var report = notification.Params.Deserialize<ProgressNotificationParams>(McpJsonUtilities.DefaultOptions);
                if (report?.ProgressToken.Token as string == token)
                    reports.Writer.TryWrite(report);
                return ValueTask.CompletedTask;
            });

        var result = await client.CallToolAsync(
            new CallToolRequestParams
            {
                Name = "sync_items",
                Arguments = new Dictionary<string, JsonElement> { ["pageSize"] = JsonSerializer.SerializeToElement(3) },
                Meta = new JsonObject { ["progressToken"] = token },
            },
            ct);

        Assert.NotNull(result.StructuredContent);
        var json = result.StructuredContent.Value;
        Assert.Equal(7, json.GetProperty("itemCount").GetInt32());
        Assert.Equal(3, json.GetProperty("pageCount").GetInt32());

        var received = new List<ProgressNotificationValue>();
        while (received.Count < 3)
            received.Add((await reports.Reader.ReadAsync(ct).AsTask().WaitAsync(TimeSpan.FromSeconds(5), ct)).Progress);

        // The client dispatches notifications concurrently, so compare sorted values, not arrival order.
        Assert.Equal([3, 6, 7], received.Select(r => (int)r.Progress).Order());
        Assert.All(received, r => Assert.Equal(7, (int?)r.Total));
    }

    [Fact]
    public async Task Unknown_order_returns_a_tool_error_the_model_can_read()
    {
        await using var client = await ConnectAsync();

        var result = await client.CallToolAsync(
            "get_sales_order",
            new Dictionary<string, object?> { ["orderNumber"] = "S-ORD999999" },
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.Contains("S-ORD999999 not found", text);
    }

    [Fact]
    public async Task Reads_sales_order_resource_from_template()
    {
        await using var client = await ConnectAsync();

        var result = await client.ReadResourceAsync(
            "bc://sales-orders/S-ORD101001", cancellationToken: TestContext.Current.CancellationToken);

        var contents = Assert.IsType<TextResourceContents>(Assert.Single(result.Contents));
        using var doc = JsonDocument.Parse(contents.Text);
        Assert.Equal("Adatum Corporation", doc.RootElement.GetProperty("customerName").GetString());
        Assert.Equal(2, doc.RootElement.GetProperty("salesOrderLines").GetArrayLength());
    }

    [Fact]
    public async Task Prompt_embeds_the_customer_number()
    {
        await using var client = await ConnectAsync();

        var prompt = await client.GetPromptAsync(
            "customer_health_check",
            new Dictionary<string, object?> { ["customerNumber"] = "40000" },
            cancellationToken: TestContext.Current.CancellationToken);

        var text = Assert.IsType<TextContentBlock>(Assert.Single(prompt.Messages).Content).Text;
        Assert.Contains("customer 40000", text);
    }
}