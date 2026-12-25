using System.Net;
using System.Text;
using IntegrationHub.Core.BusinessCentral;
using IntegrationHub.McpServer.Tools;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using Polly.Timeout;

namespace IntegrationHub.Tests;

/// <summary>Checks the OData requests the live client builds, without a real tenant.</summary>
public sealed class HttpBusinessCentralClientTests
{
    private const string ItemsUrl = "https://bc.example/v2.0/tenant-1/sandbox/api/v2.0/companies(company-1)/items";
    private const string NextLink = ItemsUrl + "?$skiptoken=abc%27123";

    private static readonly string FirstPage =
        $$"""{"value":[{{ItemJson("A")}},{{ItemJson("B")}}],"@odata.nextLink":"{{NextLink}}"}""";
    private static readonly string LastPage = $$"""{"value":[{{ItemJson("C")}}]}""";

    private static string ItemJson(string number) =>
        $$"""{"id":"00000000-0000-0000-0000-000000000001","number":"{{number}}","displayName":"x","type":"Inventory","unitPrice":1,"inventory":1}""";

    private static (HttpBusinessCentralClient Client, RecordingHandler Handler) Create(string responseJson) =>
        Create((HttpStatusCode.OK, responseJson));

    private static (HttpBusinessCentralClient Client, RecordingHandler Handler) Create(
        params (HttpStatusCode Status, string Body)[] responses)
    {
        var handler = new RecordingHandler(responses);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://bc.example/v2.0/") };
        var options = Options.Create(new BusinessCentralOptions
        {
            Mode = "Live", TenantId = "tenant-1", Environment = "sandbox", CompanyId = "company-1",
            ClientId = "x", ClientSecret = "y",
        });
        return (new HttpBusinessCentralClient(http, options), handler);
    }

    [Fact]
    public async Task Builds_company_scoped_url_with_escaped_filter()
    {
        var (client, handler) = Create("""{"value":[]}""");

        await client.SearchCustomersAsync("O'Brien", 500, TestContext.Current.CancellationToken);

        var url = Uri.UnescapeDataString(handler.LastRequest!.RequestUri!.ToString());
        Assert.StartsWith("https://bc.example/v2.0/tenant-1/sandbox/api/v2.0/companies(company-1)/customers?", url);
        Assert.Contains("$top=100", url); // clamped
        Assert.Contains("contains(displayName,'O''Brien')", url); // OData quote escaping
    }

    [Fact]
    public async Task Sales_order_lookup_expands_lines()
    {
        var (client, handler) = Create("""{"value":[]}""");

        var order = await client.GetSalesOrderAsync("S-ORD1", TestContext.Current.CancellationToken);

        Assert.Null(order);
        Assert.Contains("$expand=salesOrderLines", Uri.UnescapeDataString(handler.LastRequest!.RequestUri!.ToString()));
    }

    [Fact]
    public async Task Server_error_becomes_BusinessCentralException_with_status()
    {
        var handler = new RecordingHandler((HttpStatusCode.InternalServerError, """{"error":{"code":"Internal"}}"""));
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://bc.example/v2.0/") };
        var client = new HttpBusinessCentralClient(http, Options.Create(new BusinessCentralOptions()));

        var ex = await Assert.ThrowsAsync<BusinessCentralException>(
            () => client.SearchItemsAsync(null, 5, TestContext.Current.CancellationToken));
        Assert.Contains("500", ex.Message);
    }

    [Fact]
    public async Task Count_items_requests_count_and_returns_its_value()
    {
        var (client, handler) = Create("42");

        var count = await client.CountItemsAsync(TestContext.Current.CancellationToken);

        Assert.Equal(42, count);
        Assert.Equal(ItemsUrl + "/$count", handler.LastRequest!.RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task Failed_count_becomes_BusinessCentralException_with_status()
    {
        var (client, _) = Create((HttpStatusCode.Forbidden, "denied"));

        var ex = await Assert.ThrowsAsync<BusinessCentralException>(
            () => client.CountItemsAsync(TestContext.Current.CancellationToken));
        Assert.Contains("403", ex.Message);
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(0, 1)]
    [InlineData(500, 100)]
    public async Task Item_pages_follow_next_link_with_page_size_preference(int pageSize, int sentPageSize)
    {
        var (client, handler) = Create((HttpStatusCode.OK, FirstPage), (HttpStatusCode.OK, LastPage));
        var ct = TestContext.Current.CancellationToken;

        var pages = await client.ListItemPagesAsync(pageSize, ct).ToListAsync(ct);

        Assert.Equal(["A,B", "C"], pages.Select(page => string.Join(",", page.Select(item => item.Number))));
        Assert.Equal(
            [ItemsUrl + "?$select=id,number,displayName,type,unitPrice,inventory,baseUnitOfMeasureCode", NextLink],
            handler.Requests.Select(r => r.RequestUri!.AbsoluteUri));
        Assert.All(handler.Requests, r =>
            Assert.Equal($"odata.maxpagesize={sentPageSize}", Assert.Single(r.Headers.GetValues("Prefer"))));
    }

    [Fact]
    public async Task Error_on_second_item_page_is_thrown_after_the_first_page()
    {
        var (client, _) = Create((HttpStatusCode.OK, FirstPage), (HttpStatusCode.InternalServerError, "boom"));
        var ct = TestContext.Current.CancellationToken;
        await using var pages = client.ListItemPagesAsync(2, ct).GetAsyncEnumerator(ct);

        Assert.True(await pages.MoveNextAsync());
        var ex = await Assert.ThrowsAsync<BusinessCentralException>(async () => await pages.MoveNextAsync());
        Assert.Contains("500", ex.Message);
    }

    [Fact]
    public async Task Next_link_to_another_server_is_not_followed()
    {
        var (client, handler) = Create("""{"value":[],"@odata.nextLink":"https://evil.example/items"}""");
        var ct = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<BusinessCentralException>(async () => await client.ListItemPagesAsync(2, ct).ToListAsync(ct));

        Assert.Single(handler.Requests);
    }

    public static TheoryData<Exception> TransportFailures =>
        [new HttpRequestException("connection refused"), new TimeoutRejectedException("timed out")];

    [Theory]
    [MemberData(nameof(TransportFailures), DisableDiscoveryEnumeration = true)]
    public async Task Transport_failure_becomes_BusinessCentralException(Exception failure)
    {
        var http = new HttpClient(new ThrowingHandler(failure)) { BaseAddress = new Uri("https://bc.example/v2.0/") };
        var client = new HttpBusinessCentralClient(http, Options.Create(new BusinessCentralOptions()));

        var ex = await Assert.ThrowsAsync<BusinessCentralException>(
            () => client.CountItemsAsync(TestContext.Current.CancellationToken));
        Assert.Same(failure, ex.InnerException);
    }

    [Fact]
    public async Task Sync_items_turns_an_error_on_the_second_page_into_McpException()
    {
        var (client, handler) = Create(
            (HttpStatusCode.OK, "3"), (HttpStatusCode.OK, FirstPage), (HttpStatusCode.InternalServerError, "boom"));

        var ex = await Assert.ThrowsAsync<McpException>(() => new BusinessCentralTools(client).SyncItems(
            new Progress<ProgressNotificationValue>(), 2, TestContext.Current.CancellationToken));

        Assert.IsType<BusinessCentralException>(ex.InnerException);
        Assert.Equal(3, handler.Requests.Count);
    }

    [Fact]
    public void Live_mode_without_credentials_fails_fast()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new BusinessCentralOptions { Mode = "Live" }.Validate());
        Assert.Contains("ClientSecret", ex.Message);
    }

    private sealed class ThrowingHandler(Exception failure) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromException<HttpResponseMessage>(failure);
    }

    /// <summary>Returns the given responses in order and records every request.</summary>
    private sealed class RecordingHandler(params (HttpStatusCode Status, string Body)[] responses) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public HttpRequestMessage? LastRequest => Requests.LastOrDefault();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var (status, body) = responses[Requests.Count];
            Requests.Add(request);
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}
