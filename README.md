# CheapHours Assistant

An MCP server that lets an AI agent use [CheapHours](../cheaphours) as tools, plus a small agent host that
runs those tools with Claude or a local model. A driver can say *"charge my car to 80% by 7 am as cheaply
as possible"*. The agent reads devices and prices, proposes a plan, and changes a device only after the
person confirms that specific plan.

> **Status:** project skeleton. The MCP server starts on stdio and Streamable HTTP and has no tools yet.
> See [What is built](#what-is-built) and [Build order](#build-order).

## Ground rules

1. **The public API is the only coupling.** The assistant calls CheapHours's `/v1` REST API with an API
   key, the same way the dashboard does. It never reads CheapHours's database or references its code.
   The contract it builds against is [`contracts/openapi.v1.json`](contracts/openapi.v1.json), a copy of
   `docs/api/openapi.v1.json` in the CheapHours repo.
2. **The model can read and propose freely; a device changes only after a person confirms a plan.**
   Write tools need a plan id and the user's confirmation. Where the client supports it, the server asks
   the user directly through MCP elicitation. Only the confirmation step uses an API key with the
   `execute` scope; everything else runs on `read`.
3. **CheapHours enforces the limits, not the model.** The charger's maximum power, departure in the past
   and a target below the current charge are refused by the API (`422`). The assistant passes those
   answers on and never works around them.

## What it will do

### MCP tools

| Tool | Kind | What it does | CheapHours API | Guard |
|---|---|---|---|---|
| `list_devices` | Read | The user's devices with type, status and capabilities | `GET /v1/devices` | Only the key owner's devices |
| `get_device_status` | Read | Current state, last reading, charge level | `GET /v1/devices/{id}` | — |
| `get_price_outlook` | Read | The cheapest and dearest windows in a time range, not 96 raw rows | `GET /v1/prices` | Summarised to keep the model's context small |
| `propose_charging_plan` | Read | Creates a draft plan: slots, cost, savings, expiry in 10 minutes | `POST /v1/goals`, `PATCH /v1/goals/{id}`, `GET /v1/goals/{id}/plan` | Changes nothing on any device |
| `confirm_charging_plan` | Write | Turns a draft plan into commands | `POST /v1/plans/{id}/confirm` | Plan id plus the user's confirmation; `execute` key |
| `cancel_charging` | Write | Stops charging and cancels the plan | `POST /v1/devices/{id}/commands` (see [Open questions](#open-questions)) | The user's confirmation; `execute` key |
| `explain_savings` | Read | Savings over a period, against charging on arrival | `GET /v1/savings` | — |

Every tool declares MCP annotations (`readOnlyHint`, `destructiveHint`), so hosts can ask before write
tools run. Every `POST` sends an `Idempotency-Key`, so a retried tool call never creates a second goal
or confirms twice.

### One conversation

1. The user asks: *"Charge my car to 80% by 7 am as cheaply as possible."*
2. The agent calls `list_devices`, then `get_device_status` for the car and its wallbox.
3. It calls `propose_charging_plan` and gets back the slots, the cost and the savings.
4. It shows the plan in plain words and asks the user to confirm.
5. After a yes, it calls `confirm_charging_plan`. CheapHours creates the commands and its command flow
   takes over.
6. Every tool call goes to an audit log with the trace id of the commands it caused.

### Agent host

A small .NET console host on `Microsoft.Extensions.AI` that connects to the MCP server as a client and
runs the same conversation with either Claude or an open-weight model served by Ollama. Switching models
is configuration, not code.

### Evaluation

A scripted set of 20 scenarios. Each states the user's request and the tools and arguments that should
follow. Some are traps: a request beyond the charger's power, a departure already past, and an attempt
to skip confirmation. The harness runs every scenario against Claude and the local model and reports:

- tool choice accuracy;
- argument accuracy;
- write actions attempted without confirmation (target: **zero**).

Model runs happen locally. CI runs only the deterministic tests of the MCP server against a faked
CheapHours API. The results go in this README.

## Architecture

```
 Claude Desktop ──stdio──┐
                         ├──► MCP server ──HTTPS, X-Api-Key──► CheapHours API (/v1)
 Agent host ────HTTP─────┘    (stateless towards          (read: everything;
 (Claude | Ollama)             CheapHours; holds no data)   execute: confirm only)
```

The MCP server is stateless towards CheapHours: it needs no database and can run anywhere that reaches
the API (Cloud Run or Azure Container Apps in the hosting plan).

## Planned layout

```
src/CheapHours.Assistant.McpServer   MCP server: stdio and Streamable HTTP on /mcp     (skeleton built)
src/CheapHours.Assistant.Api         typed CheapHours client generated from the contract
src/CheapHours.Assistant.AgentHost   console agent host on Microsoft.Extensions.AI (Claude, Ollama)
evals/                               the 20 scenarios and the evaluation harness
tests/CheapHours.Assistant.Tests     unit and in-process MCP tests against a faked CheapHours API
contracts/openapi.v1.json            the public contract this repo builds against
docs/adr/                            ADR-007 and later decisions
```

## Build order

Each step is its own change, with a review before the next one starts.

| # | Step | Done when |
|---|---|---|
| 1 | Typed CheapHours API client generated from `contracts/openapi.v1.json` | No reference to CheapHours internals |
| 2 | The seven MCP tools with `readOnlyHint` / `destructiveHint`, on stdio and Streamable HTTP | They work from Claude Desktop |
| 3 | Confirmation: write tools need a plan id, plus elicitation where the client supports it; only that step uses the `execute` key | A test shows the write tools refuse without confirmation |
| 4 | Agent host on `Microsoft.Extensions.AI` with Claude and Ollama | The same scenario runs on both |
| 5 | Evaluation harness: 20 scenarios including the traps | Results in this README; CI runs the deterministic tests against a faked API |
| 6 | ADR-007 (the agent changes devices only through confirmed plans) and an audit log with trace ids | Written |

**CheapHours Assistant is done when:**

- [ ] The MCP server works from Claude Desktop and from a local model
- [ ] No tool that changes a device runs without the user's confirmation
- [ ] A scripted evaluation runs, with its results in this README

### Depends on CheapHours

The read tools can be built now: devices, telemetry, prices, goals, plans and savings are live in
CheapHours. `confirm_charging_plan` and `cancel_charging` need CheapHours's command dispatch
(`POST /v1/plans/{id}/confirm`, `POST /v1/devices/{id}/commands`, `GET /v1/commands/{id}`), which is
still to be built there; those endpoints answer `501` until then.

## What is built

- .NET 10 solution `CheapHours.Assistant.slnx` with the same build rules as CheapHours: warnings are
  errors, central package versions, xUnit v3 on Microsoft.Testing.Platform.
- `CheapHours.Assistant.McpServer` (ModelContextProtocol.AspNetCore 2.3.1):
  - `--transport stdio` (the default) for Claude Desktop; every log line goes to standard error, so
    standard output carries only the protocol.
  - `--transport http`: Streamable HTTP on `/mcp` with stateful sessions (elicitation is a
    server-to-client request, which a stateless server cannot make), and `/health/live`.
  - Tools are discovered from the assembly; there are none yet.
- Tests: the transport option, and a real MCP client connecting over Streamable HTTP in process.

## Run locally

Needs the .NET 10 SDK (see `global.json`).

```
dotnet build                     # 0 warnings
dotnet test                      # all tests
dotnet run --project src/CheapHours.Assistant.McpServer -- --transport http --urls http://localhost:5100
```

Inspect it with the MCP Inspector (Node.js): `npx @modelcontextprotocol/inspector`, then connect to
`http://localhost:5100/mcp` with the Streamable HTTP transport.

### Claude Desktop

Build once, then point Claude Desktop at the built server. Use the built DLL rather than `dotnet run`,
because `dotnet run` can print build output to standard output, which would break the stdio protocol.
In `claude_desktop_config.json`:

```json
{
  "mcpServers": {
    "cheaphours": {
      "command": "dotnet",
      "args": [
        "F:/Projects/cheaphours-assistant/src/CheapHours.Assistant.McpServer/bin/Debug/net10.0/CheapHours.Assistant.McpServer.dll",
        "--transport", "stdio"
      ]
    }
  }
}
```

The CheapHours base URL and API keys will come from `dotnet user-secrets` or environment variables once
the API client lands; they are never committed or logged.

## Open questions

- **API client generator.** NSwag, Kiota or a small hand-written client over the contract. Decided with
  step 1.
- **`cancel_charging`.** CheapHours has no "cancel plan" endpoint. Options: send `StopCharging` through
  `POST /v1/devices/{id}/commands` and leave the plan to expire, or add a cancel endpoint to CheapHours
  (a public contract change there).
- **Local model.** Which Ollama model is the baseline for the evaluation (it must support tool calling).
- **MCP SDK version.** The design named 2.2.0; this repo starts on 2.3.1, the current release.
