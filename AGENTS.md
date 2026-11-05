# AGENTS.md

How AI coding agents (Claude Code, Codex, others) work in this repo, and what is built so far.
**Agents keep the "Status" section current:** when something lands, move it from "Left to build" to
"Done". Describe features, not phases or dates.

## Project

CheapHours Assistant is an MCP server and a small agent host over CheapHours's public `/v1` API. The
model may read and propose freely; a device changes only after a person confirms a specific plan. The
README describes the tools, the confirmation rule, the evaluation and the build order.

| Source | What it holds |
|---|---|
| `README.md` | What the assistant does, its tools, build order and open questions |
| `contracts/openapi.v1.json` | The CheapHours public contract this repo builds against (a copy) |
| Notion: *CheapHours: System Design*, section "AI agent layer" | The original design |
| CheapHours repo, `AGENTS.md` | The core's status; which `/v1` endpoints are live |

## Status

**Next:** step 1 of the build order, the typed CheapHours API client.

### Done

- **Skeleton:** `CheapHours.Assistant.slnx`, .NET 10, warnings are errors, central package versions,
  xUnit v3 on Microsoft.Testing.Platform.
- **MCP server host:** stdio (default; logs to standard error) and Streamable HTTP on `/mcp` (stateful
  sessions, for elicitation) with `/health/live`; server name `cheaphours-assistant`; tools discovered
  from the assembly (none yet).
- **Tests:** transport option parsing; a real MCP client connecting over Streamable HTTP in process.

### Left to build

- Typed CheapHours API client from `contracts/openapi.v1.json`.
- The seven tools with `readOnlyHint` / `destructiveHint`.
- Confirmation for write tools (plan id, elicitation, `execute` key only there).
- Agent host on `Microsoft.Extensions.AI` with Claude and Ollama.
- Evaluation harness (20 scenarios, traps included), results in the README.
- ADR-007 and an audit log with trace ids.

## Commands

```
dotnet build                     # must report 0 warnings
dotnet test                      # all tests (no Docker needed)
dotnet run --project src/CheapHours.Assistant.McpServer -- --transport http --urls http://localhost:5100
dotnet run --project src/CheapHours.Assistant.McpServer --no-build -- --transport stdio
```

## Conventions

The same as the CheapHours repo, where they apply:

- C# file-scoped namespaces, one public type per file, `sealed` by default, records for data; types are
  `internal` unless another assembly needs them (tests see internals).
- Inject `TimeProvider`; all times are `DateTimeOffset` in UTC; convert to Europe/Berlin only for display.
- In stdio mode nothing may write to standard output except the MCP transport.
- Tool results are short and readable by a model: summaries, not raw API pages.
- CheapHours's Problem Details are passed on as clear tool errors, never as exceptions that kill the
  session.

## Testing

- Unit and in-process MCP tests (a real `McpClient` against the server on `TestServer`).
- Tools are tested against a faked CheapHours API built from the contract, never against mocks of our own
  interfaces.
- Every write tool has a test showing it refuses without confirmation.
- Model runs (Claude, Ollama) are local only; CI runs only deterministic tests.

## Boundaries

**Always**
- Run `dotnet build` and `dotnet test` before marking work done; paste failures verbatim.
- Keep the Status section current.
- Keep API keys, tokens and model provider keys out of logs, errors, tests and commits.

**Ask first**
- Adding a package not named in the README or the active change.
- Changing the tool list, a tool's name or arguments, or the confirmation rule.
- Updating `contracts/openapi.v1.json` (it must match the CheapHours repo).
- Committing, pushing, creating branches or PRs. Commit messages are one compact line that says only
  what the commit completes and carry no co-author trailer.

**Never**
- Reference CheapHours code or its database; the `/v1` API is the only way in.
- Let a write tool run without the user's confirmation, or use the `execute` key outside confirmation.
- Delete or skip a failing test to get green.
