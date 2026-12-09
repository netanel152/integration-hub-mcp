# integration-hub-mcp

An MCP (Model Context Protocol) server that gives AI assistants such as Claude read access to
**Microsoft Dynamics 365 Business Central**: customers, items, inventory and sales orders.

Built in C# on .NET 10 with the official [MCP C# SDK](https://github.com/modelcontextprotocol/csharp-sdk).
It runs over **stdio** (Claude Desktop, Claude Code) or **Streamable HTTP** (remote clients, containers),
and has a **mock mode** with CRONUS-style demo data, so it runs with no Business Central tenant.

```
"Can order S-ORD101004 ship today?"
  -> get_sales_order            (BC API v2.0, $expand=salesOrderLines)
  -> get_item_availability x2   (inventory on hand vs. ordered quantity)
  <- "Blocked by 2 lines: BERLIN Guest Chair short by 5, ATHENS Mobile Pedestal short by 2."
```

## What it exposes

| MCP primitive | Name | What it does |
|---|---|---|
| Tool | `search_customers`, `get_customer` | Customer lookup with balance due and blocked status |
| Tool | `search_items`, `get_item_availability` | Item lookup, and "can we ship N of this?" |
| Tool | `list_sales_orders`, `get_sales_order` | Orders by customer/status, one order with its lines |
| Resource | `bc://company` | Connected company, environment, mode and record counts |
| Resource template | `bc://customers/{customerNumber}`, `bc://sales-orders/{orderNumber}` | Records a user can attach as context |
| Prompt | `customer_health_check`, `check_order_fulfillment` | Support workflows packaged as slash commands |

All tools are annotated read-only and idempotent and return structured output with a JSON schema.

## Architecture

```mermaid
flowchart LR
    C[MCP client<br/>Claude Desktop / Claude Code / agent] -- stdio or Streamable HTTP --> S
    subgraph S[integration-hub-mcp]
        T[Tools / Resources / Prompts] --> I[IBusinessCentralClient]
        I --> M[Mock client<br/>CRONUS demo data]
        I --> H[HTTP client<br/>OData v2.0]
    end
    H -- OAuth 2.0 client credentials<br/>retry + circuit breaker --> BC[(Business Central<br/>API v2.0)]
    H -.token.-> E[Microsoft Entra ID]
```

Key decisions are written up in [docs/architecture.md](docs/architecture.md):
stateless HTTP for horizontal scaling, a cached client-credentials token handler, a standard
resilience pipeline (retries on 429/5xx, circuit breaker, timeouts), and BC errors mapped to
MCP tool errors the model can read and act on.

## Run it

Requires the .NET 10 SDK.

```bash
# Streamable HTTP on http://localhost:5000/mcp (mock data)
dotnet run --project src/IntegrationHub.McpServer

# stdio
dotnet run --project src/IntegrationHub.McpServer -- --stdio

# Docker
docker build -t integration-hub-mcp . && docker run -p 8080:8080 integration-hub-mcp
```

Try it with the MCP Inspector: `npx @modelcontextprotocol/inspector`, then connect to `http://localhost:5000/mcp`.

### Claude Desktop / Claude Code

```json
{
  "mcpServers": {
    "business-central": {
      "command": "dotnet",
      "args": ["run", "--project", "/path/to/integration-hub-mcp/src/IntegrationHub.McpServer", "--", "--stdio"]
    }
  }
}
```

### Connect a real Business Central sandbox

1. Register an app in Microsoft Entra ID with the `API.ReadWrite.All` application permission for Dynamics 365 Business Central.
2. In Business Central, open **Microsoft Entra Applications**, add the client ID and grant it read permissions.
3. Set the configuration (user secrets or environment variables, never appsettings in git):

```bash
cd src/IntegrationHub.McpServer
dotnet user-secrets set BusinessCentral:Mode Live
dotnet user-secrets set BusinessCentral:TenantId <tenant-guid>
dotnet user-secrets set BusinessCentral:Environment sandbox
dotnet user-secrets set BusinessCentral:CompanyId <company-guid>
dotnet user-secrets set BusinessCentral:ClientId <app-client-id>
dotnet user-secrets set BusinessCentral:ClientSecret <secret>
```

The server fails fast at startup if Live mode is missing any of these.

## Tests

```bash
dotnet test
```

End-to-end tests start the server in-process and drive it with the official MCP client over
Streamable HTTP. Unit tests check the OData requests the live client builds (company scoping,
`$top` clamping, quote escaping, `$expand`) and its error handling. CI runs both and builds the Docker image.

## Roadmap

Being extended topic by topic alongside Anthropic's *MCP: Advanced Topics* course, plus a Python eval agent
that drives the server through Claude and scores how well its tools answer real support questions.
See [docs/roadmap.md](docs/roadmap.md).

## License

MIT
