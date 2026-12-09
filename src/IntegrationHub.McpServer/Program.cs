using IntegrationHub.Core;
using IntegrationHub.McpServer.Prompts;
using IntegrationHub.McpServer.Resources;
using IntegrationHub.McpServer.Tools;
using ModelContextProtocol.AspNetCore;

// One server, two transports:
//   --stdio  : the client launches the server as a child process (Claude Desktop, Claude Code).
//   default  : Streamable HTTP on /mcp, for remote clients and container hosting.
var useStdio = args.Contains("--stdio");

if (useStdio)
{
    var builder = Host.CreateApplicationBuilder(args);
    // stdout carries JSON-RPC messages in stdio mode, so all logs must go to stderr.
    builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
    builder.Services.AddBusinessCentral(builder.Configuration);
    builder.Services.AddMcpServer(ConfigureServerInfo)
        .WithStdioServerTransport()
        .WithIntegrationHubPrimitives();
    await builder.Build().RunAsync();
}
else
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Services.AddBusinessCentral(builder.Configuration);
    builder.Services.AddMcpServer(ConfigureServerInfo)
        .WithHttpTransport(o =>
        {
            // Stateless: any instance can serve any request, so the server scales
            // horizontally behind a load balancer with no sticky sessions.
            // Trade-off: no server-initiated requests (sampling, roots) outside MRTR.
            // See docs/architecture.md.
            o.SessionMode = builder.Configuration.GetValue("Mcp:Stateless", true)
                ? HttpServerSessionMode.Stateless
                : HttpServerSessionMode.Stateful;
        })
        .WithIntegrationHubPrimitives();
    builder.Services.AddHealthChecks();

    var app = builder.Build();
    app.MapHealthChecks("/health");
    app.MapMcp("/mcp");
    await app.RunAsync();
}

static void ConfigureServerInfo(ModelContextProtocol.Server.McpServerOptions o)
{
    o.ServerInfo = new() { Name = "integration-hub-mcp", Version = "0.1.0" };
    o.ServerInstructions =
        "Read-only access to a Microsoft Dynamics 365 Business Central company: customers, items, " +
        "inventory and sales orders. Use numbers (customer 10000, item 1896-S, order S-ORD101001) to look up records.";
}

internal static class McpBuilderExtensions
{
    public static IMcpServerBuilder WithIntegrationHubPrimitives(this IMcpServerBuilder builder) =>
        builder
            .WithTools<BusinessCentralTools>()
            .WithResources<BusinessCentralResources>()
            .WithPrompts<BusinessCentralPrompts>();
}

// Exposed for WebApplicationFactory in the integration tests.
public partial class Program;
