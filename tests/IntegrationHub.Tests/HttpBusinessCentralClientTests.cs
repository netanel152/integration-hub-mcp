using System.Net;
using System.Text;
using IntegrationHub.Core.BusinessCentral;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Tests;

/// <summary>Checks the OData requests the live client builds, without a real tenant.</summary>
public sealed class HttpBusinessCentralClientTests
{
    private static (HttpBusinessCentralClient Client, RecordingHandler Handler) Create(string responseJson)
    {
        var handler = new RecordingHandler(responseJson);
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
        var handler = new RecordingHandler("""{"error":{"code":"Internal"}}""", HttpStatusCode.InternalServerError);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://bc.example/v2.0/") };
        var client = new HttpBusinessCentralClient(http, Options.Create(new BusinessCentralOptions()));

        var ex = await Assert.ThrowsAsync<BusinessCentralException>(
            () => client.SearchItemsAsync(null, 5, TestContext.Current.CancellationToken));
        Assert.Contains("500", ex.Message);
    }

    [Fact]
    public void Live_mode_without_credentials_fails_fast()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => new BusinessCentralOptions { Mode = "Live" }.Validate());
        Assert.Contains("ClientSecret", ex.Message);
    }

    private sealed class RecordingHandler(string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastRequest = request;
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}
