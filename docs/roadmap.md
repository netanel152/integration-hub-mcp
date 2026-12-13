# Roadmap

Each item maps a topic from Anthropic's *MCP: Advanced Topics* course to a real integration scenario.

- [x] **Core primitives**: tools, resources, resource templates, prompts over BC API v2.0
- [x] **Transports**: stdio and Streamable HTTP (stateless), Docker image, health endpoint
- [ ] **Progress notifications** (next): `sync_items` pages through the full item list and reports progress per page through `IProgress<ProgressNotificationValue>`. In 2026-07-28, `notifications/progress` still flows on the response stream of the request it belongs to.
- [ ] **Webhooks to notifications**: endpoint that receives BC webhook subscriptions and notifies clients that a resource changed. In 2026-07-28 this goes through `subscriptions/listen` (opt-in `resourceSubscriptions`), which replaces `resources/subscribe` and the HTTP GET stream.

## Alignment with MCP spec 2026-07-28

The [2026-07-28 changelog](https://modelcontextprotocol.io/specification/2026-07-28/changelog) makes the protocol stateless
(no `initialize` handshake, no `Mcp-Session-Id`) and deprecates Roots, Sampling and Logging (SEP-2577).
The C# SDK has targeted this revision since 2.0.0, and the server is on the latest release (2.4.1),
so most of the protocol work is already done by the SDK. Each item below is about using it on purpose and testing it.

- [ ] **`server/discover` and statelessness**: the SDK already answers `server/discover` and falls back to `initialize` for older clients; the HTTP transport already runs with `HttpServerSessionMode.Stateless`. Add tests that call `server/discover` (versions, capabilities, `serverInfo`) and that an older `2025-11-25` client still connects through `initialize`.
- [ ] **`ttlMs` and `cacheScope`**: the SDK fills safe defaults when a handler leaves them unset (`TimeToLive = 0`, `CacheScope.Private`, so nothing is cached). Set real values: tool, prompt and resource template lists are the same for every user (`Public`, long TTL); `resources/read` on customers and sales orders is tenant data (`Private`, short TTL). Keep `tools/list` in a deterministic order.
- [ ] **OpenTelemetry instead of MCP logging**: trace every BC call as a span instead of sending `notifications/message`. The SDK emits activities on the `Experimental.ModelContextProtocol` source and propagates `traceparent`/`tracestate` through `_meta`; add ASP.NET Core and `HttpClient` instrumentation and an OTLP exporter. Plain logs stay on `stderr` (already the case for stdio).
- [ ] **MRTR (multi round-trip requests)**, later: a tool that needs more input mid-call returns `InputRequiredResult` and the client retries with `inputResponses` (for example, ask which company to use when the tenant has several). This replaces server-initiated requests such as elicitation, sampling and roots.

Dropped after 2026-07-28, because the features are deprecated (still working in the SDK, but marked obsolete with `MCP9005`):

- ~~**Sampling**: `explain_sync_failure` through the client's LLM~~. If it comes back, call the LLM provider API directly.
- ~~**Roots**: `import_field_mapping` limited to client-approved folders~~. If it comes back, take the file through a tool parameter, a resource URI or server configuration.
- ~~**MCP logging** for each BC call~~: replaced by the OpenTelemetry item.
- ~~**Stateful vs stateless**~~: the protocol is stateless now; covered by the `server/discover` item.

## Python eval agent (`evals/`)

A small Python agent next to the C# server: it connects to the server as an MCP client
(official Python SDK, Streamable HTTP against mock mode), lets Claude answer a fixed set of
BC support questions with the server's tools, and grades the results.

- [ ] Eval dataset: ~20 questions with expected outcomes (for example "Can S-ORD101004 ship?" -> blocked by 2 lines)
- [ ] Agent loop with the Anthropic SDK: tool calls routed to the MCP server
- [ ] Graders: code checks first (right tools called, right numbers in the answer), LLM-as-judge only where needed
- [ ] Report: pass rate, tool-call count and latency per question; fails on regression
- [ ] CI job that starts the server in Docker and runs the evals (API key as a repository secret, manual trigger)
