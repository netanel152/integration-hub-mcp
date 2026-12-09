# Roadmap

Each item maps a topic from Anthropic's *MCP: Advanced Topics* course to a real integration scenario.

- [x] **Core primitives**: tools, resources, resource templates, prompts over BC API v2.0
- [x] **Transports**: stdio and Streamable HTTP (stateless), Docker image, health endpoint
- [ ] **Progress and logging notifications**: `sync_items` pages through the full item list and reports progress per page; MCP logging for each BC call
- [ ] **Sampling**: `explain_sync_failure` sends a failed webhook payload and the BC error to the client's LLM and returns a root-cause summary, with no API key on the server
- [ ] **Roots**: `import_field_mapping` reads mapping/CSV files only from folders the client has approved
- [ ] **Webhooks to notifications**: endpoint that receives BC webhook subscriptions and sends `notifications/resources/updated` to subscribed clients
- [ ] **Stateful vs stateless**: document and test which features need sessions or MRTR

## Python eval agent (`evals/`)

A small Python agent next to the C# server: it connects to the server as an MCP client
(official Python SDK, Streamable HTTP against mock mode), lets Claude answer a fixed set of
BC support questions with the server's tools, and grades the results.

- [ ] Eval dataset: ~20 questions with expected outcomes (for example "Can S-ORD101004 ship?" -> blocked by 2 lines)
- [ ] Agent loop with the Anthropic SDK: tool calls routed to the MCP server
- [ ] Graders: code checks first (right tools called, right numbers in the answer), LLM-as-judge only where needed
- [ ] Report: pass rate, tool-call count and latency per question; fails on regression
- [ ] CI job that starts the server in Docker and runs the evals (API key as a repository secret, manual trigger)
