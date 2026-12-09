# Roadmap

Each item maps a topic from Anthropic's *MCP: Advanced Topics* course to a real integration scenario.

- [x] **Core primitives**: tools, resources, resource templates, prompts over BC API v2.0
- [x] **Transports**: stdio and Streamable HTTP (stateless), Docker image, health endpoint
- [ ] **Progress and logging notifications**: `sync_items` pages through the full item list and reports progress per page; MCP logging for each BC call
- [ ] **Sampling**: `explain_sync_failure` sends a failed webhook payload and the BC error to the client's LLM and returns a root-cause summary, with no API key on the server
- [ ] **Roots**: `import_field_mapping` reads mapping/CSV files only from folders the client has approved
- [ ] **Webhooks to notifications**: endpoint that receives BC webhook subscriptions and sends `notifications/resources/updated` to subscribed clients
- [ ] **Stateful vs stateless**: document and test which features need sessions or MRTR
