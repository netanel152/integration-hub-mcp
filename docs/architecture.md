# Architecture decisions

## Mock mode is the default

Anyone reviewing the repo can clone it and run it in one command. `IBusinessCentralClient` has two
implementations; `BusinessCentral:Mode` picks one at startup. Tests run against the mock, so CI needs
no secrets.

## Stateless Streamable HTTP

The HTTP transport runs in stateless mode (`Mcp:Stateless`, default `true`). Any instance can serve any
request, so the server can scale out behind a load balancer without sticky sessions.

The trade-off: in stateless mode the server cannot open its own requests to the client (sampling,
roots, elicitation) except through multi round-trip requests (MRTR) in newer protocol revisions.
Features that need them are tracked in the roadmap, and `Mcp:Stateless=false` switches to sessions
when a deployment needs them.

## Auth: OAuth 2.0 client credentials

Business Central's API is called as an application, not as a user. `ClientCredentialsTokenHandler`
is a `DelegatingHandler` that gets a token from Microsoft Entra ID, caches it, and refreshes it
5 minutes before expiry. It is registered as a singleton so the cached token survives
`HttpClientFactory` handler rotation, and a semaphore stops parallel calls from all fetching a token at once.

## Resilience

The BC `HttpClient` uses `AddStandardResilienceHandler()`: retries with exponential backoff and jitter
on 429 and 5xx (BC throttles under load), a circuit breaker, and per-attempt and total timeouts.

## Errors the model can use

BC failures become `BusinessCentralException` with the status code and a truncated body, and tools turn
them into `McpException`. The client receives `isError: true` with a readable message
("Sales order S-ORD999999 not found.") instead of a generic failure, so the model can correct
itself, for example by searching first.

## Read-only by design

Every tool is annotated `readOnlyHint` and `idempotentHint`, so clients can auto-approve them.
Write operations (posting orders, changing customers) are deliberately out of scope until they
can be gated behind confirmation.

## OData queries

Filters use OData string literals with single quotes doubled, and the values are URL-encoded.
`$top` is clamped to 1 to 100 to keep responses small for the model's context window.
Order lines come in the same request through `$expand=salesOrderLines`.
