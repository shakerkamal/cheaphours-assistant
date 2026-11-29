# CheapHours Assistant

[![CI](https://github.com/shakerkamal/cheaphours-assistant/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/shakerkamal/cheaphours-assistant/actions/workflows/ci.yml)

An MCP server that lets an AI agent use [CheapHours](../cheaphours) as tools, plus a small agent host that
runs those tools with Claude or a local model. A driver can say *"charge my car to 80% by 7 am as cheaply
as possible"*. The agent reads devices and prices, proposes a plan, and changes a device only after the
person confirms that specific plan.

> **Status:** the typed CheapHours API client is built and registered in the MCP server, which starts on stdio
> and Streamable HTTP and has no tools yet. See [What is built](#what-is-built) and [Build order](#build-order).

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
| `cancel_charging` | Write | Stops charging and cancels the plan | `POST /v1/goals/{id}/cancel`, planned in CheapHours (see [Depends on CheapHours](#depends-on-cheaphours)) | The user's confirmation; `execute` key |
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
src/CheapHours.Assistant.McpServer   MCP server: stdio and Streamable HTTP on /mcp     (built; no tools yet)
src/CheapHours.Assistant.Api         typed CheapHours client, hand-written over the contract (built)
src/CheapHours.Assistant.AgentHost   console agent host on Microsoft.Extensions.AI (Claude, Ollama)
evals/                               the 20 scenarios and the evaluation harness
tests/CheapHours.Assistant.Tests     unit and in-process MCP tests against a faked CheapHours API
contracts/openapi.v1.json            the public contract this repo builds against (a synced copy)
contracts/openapi.v1.source.json     where the copy came from: repository, commit, path, SHA-256
scripts/sync-contract.sh             copies the contract from a CheapHours checkout and records its source
docs/adr/                            ADR-007 and later decisions
```

## Build order

Each step is its own change, with a review before the next one starts.

| # | Step | Done when |
|---|---|---|
| 1 | Typed CheapHours API client over `contracts/openapi.v1.json` (**built**) | No reference to CheapHours internals |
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

Every endpoint the client calls is live in CheapHours: devices, telemetry, prices, goals, plans and savings,
and command dispatch (`POST /v1/plans/{id}/confirm`, `POST /v1/devices/{id}/commands`, `GET /v1/commands/{id}`).

`cancel_charging` waits for one CheapHours change: an additive `POST /v1/goals/{id}/cancel` (`execute` scope,
idempotent) that stops charging if it is running and cancels the plan's unsent commands. It is proposed in the
CheapHours repo before step 3 and then synced here with `scripts/sync-contract.sh`. The contract tests fail until
the new operation gets a client call or a reason it is unused.

## What is built

- .NET 10 solution `CheapHours.Assistant.slnx` with the same build rules as CheapHours: warnings are
  errors, central package versions, a committed `packages.lock.json` per project, and `NuGetAudit` failing the
  restore on any known vulnerability. Tests run on xUnit v3 and Microsoft.Testing.Platform.
- **The contract copy and its source.** `contracts/openapi.v1.json` is byte for byte CheapHours's
  `docs/api/openapi.v1.json` at the commit named in `contracts/openapi.v1.source.json`, with LF line endings on
  every checkout. A test fails when the copy no longer hashes to the record (a hand edit).
- **`CheapHours.Assistant.Api`**, the typed client:
  - `CheapHoursReadClient` makes the ten `read`-scope calls with the read key only; `CheapHoursExecuteClient`
    makes the two `execute`-scope calls (confirm a plan, send a device command) with the execute key only. Without
    an execute key, execute calls return a not-configured problem and send nothing.
  - Every call returns `ApiResult<T>`: the parsed response, or an `ApiProblem` whose kind is one per CheapHours
    problem type, plus `Unknown`, `UnexpectedResponse` (the body is never kept), `Unreachable` (timeouts and
    refused connections) and `NotConfigured`. Problems keep the status, title, detail, `traceId`, field errors and
    `Retry-After`; on 401 and 403 they name the key's setting. Only the caller's cancellation throws.
  - Every POST takes an `IdempotencyKey` from its caller. Ids are typed (`dev_`, `goal_`, `plan_`, `cmd_`), times
    are UTC on the wire, and enum values CheapHours adds later read as `Unknown`.
  - Settings are checked at startup; errors name the setting and never its value; `X-Api-Key` is redacted from the
    HTTP client logs.
- **`CheapHours.Assistant.McpServer`** (ModelContextProtocol.AspNetCore 2.3.1):
  - `--transport stdio` (the default) for Claude Desktop; every log line goes to standard error, so
    standard output carries only the protocol.
  - `--transport http`: Streamable HTTP on `/mcp` with stateful sessions (elicitation is a
    server-to-client request, which a stateless server cannot make), and `/health/live`.
  - Both transports register the API clients. Without a base URL and a read key the server exits with code 3 and
    names the missing settings on standard error.
  - Tools are discovered from the assembly; there are none yet.
- **Tests**, all without network access beyond a local fake:
  - Contract tests: every client call is a documented operation (method and path) sent with the key of its
    `x-required-scope`, every POST carries `Idempotency-Key`, every contract operation has a call (or a reason it is
    unused), every record matches its schema (names, required members, nullability, JSON types), and every problem
    type has its own kind.
  - The clients against a faked CheapHours API (WireMock): each call parses its sample; paging, UTC query times,
    timeouts, refused connections, HTML 502s, validation errors, `Retry-After` and cancellation.
  - Secrecy: with random keys and logging at Trace, no log entry, problem or exception contains a key.
  - The MCP server: the transport option, a real MCP client over Streamable HTTP in process, and startup that
    fails without the settings.

## Run locally

Needs the .NET 10 SDK (see `global.json`).

```
dotnet restore --locked-mode     # what CI restores; fails on a stale lock file or a vulnerable package
dotnet build                     # 0 warnings
dotnet test                      # all tests
DOTNET_ENVIRONMENT=Development dotnet run --project src/CheapHours.Assistant.McpServer -- --transport http --urls http://localhost:5100
```

The server needs its [settings](#configuration) to start; `DOTNET_ENVIRONMENT=Development` makes it read them from
`dotnet user-secrets`.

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
      ],
      "env": {
        "DOTNET_ENVIRONMENT": "Development",
        "CheapHours__BaseUrl": "http://localhost:5080"
      }
    }
  }
}
```

The keys stay out of this file: with `DOTNET_ENVIRONMENT=Development` the server reads them from
`dotnet user-secrets` (see [Configuration](#configuration)).

## Configuration

The server reads the `CheapHours` section from `appsettings.json`, user secrets (in Development) and environment
variables (`CheapHours__BaseUrl` and so on), and checks it at startup. A missing or invalid setting stops the server
with exit code 3; the message names the setting and never shows its value.

| Setting | Required | What it is |
|---|---|---|
| `CheapHours:BaseUrl` | yes | The CheapHours API, for example `http://localhost:5080`. It must be https, except to a loopback host. |
| `CheapHours:ReadApiKey` | yes | A key with the `read` scope: every tool except confirmation. |
| `CheapHours:ExecuteApiKey` | no | A key with the `execute` scope. Without it, confirming a plan and sending a command return "not configured" and send nothing. |
| `CheapHours:Timeout` | no | How long one call may take, `00:00:01` to `00:01:00`; default `00:00:10`. |

Keys are set with user secrets locally and environment variables in a deployment, never in a committed file:

```
dotnet user-secrets set --project src/CheapHours.Assistant.McpServer "CheapHours:BaseUrl" "http://localhost:5080"
dotnet user-secrets set --project src/CheapHours.Assistant.McpServer "CheapHours:ReadApiKey" "<read key>"
dotnet user-secrets list --project src/CheapHours.Assistant.McpServer
```

The keys never appear in logs: `X-Api-Key` is redacted from the HTTP client's logs, and a test checks every log
entry at Trace level.

## Sync the contract

`contracts/openapi.v1.json` must stay identical to CheapHours's `docs/api/openapi.v1.json`. After a contract change
lands in CheapHours:

```
scripts/sync-contract.sh ../cheaphours        # the default path; Git Bash on Windows
```

The script copies the file from the checkout's `HEAD` commit (so the line endings are the committed ones), records
the repository, commit and SHA-256 in `contracts/openapi.v1.source.json`, and prints the old and new commit. It
refuses a checkout whose contract has uncommitted changes, and changes nothing when it fails. Commit both files
together; the contract tests then show what the client must change.

## CI

GitHub Actions, on Linux. No workflow needs a repository secret, so pull requests from forks get the same checks
with a read-only token.

| Workflow | When | What it checks |
|---|---|---|
| `ci.yml` | Pull requests to `main`, pushes to `main`, by hand | `lint`: actionlint on the workflows. `test`: locked, audited restore; Release build with warnings as errors; every test, with TRX results kept for 14 days even when tests fail. `contract`: `contracts/openapi.v1.json` is byte for byte the CheapHours contract at the commit its source record names. |
| `contract-freshness.yml` | Mondays, by hand | The copy against CheapHours's `main`. It fails, naming both commits and the sync command, when CheapHours's contract has moved on; it never writes. |
| `codeql.yml` | Pull requests, `main`, Mondays | CodeQL (`security-extended`) for the C# code, built as CI builds it. Only its job may write security events. |
| `dependabot.yml` | Weekly | Grouped update proposals for NuGet packages and GitHub Actions. |

Every workflow follows the policy that `WorkflowPolicyTests` checks on the workflow text, with each rule proven by a
planted violation: third-party actions are pinned to a commit SHA with the version in a comment, the default token is
exactly `contents: read`, every job has `timeout-minutes`, and no workflow uses `pull_request_target`. A new push to a
pull request cancels its earlier run; runs for `main` queue.

After the first green run on `main`, add these as required status checks in the branch protection for `main`:
`lint`, `test`, `contract` and `analyze (csharp)` (CodeQL).

Run the same checks locally (Git Bash; elsewhere use `"$PWD"`):

```
dotnet restore --locked-mode && dotnet build --configuration Release && dotnet test
MSYS_NO_PATHCONV=1 docker run --rm -v "$(pwd -W):/repo" -w /repo rhysd/actionlint:1.7.12 -color
dotnet test --project tests/CheapHours.Assistant.Tests --filter-class "*WorkflowPolicyTests"
```

## Open questions

- **API client generator.** Decided: a hand-written client. It is about twelve calls; NSwag and Kiota add a
  generator whose output fights warnings-as-errors, neither knows `x-required-scope` (so neither could split the
  clients by key), and they throw on non-2xx answers, which is the opposite of what tools need. Drift from the
  contract is caught by the contract tests instead.
- **`cancel_charging`.** Decided: an additive `POST /v1/goals/{id}/cancel` in CheapHours (see
  [Depends on CheapHours](#depends-on-cheaphours)), not a bare `StopCharging` that leaves the plan to start charging
  again at its next slot.
- **Local model.** Which Ollama model is the baseline for the evaluation (it must support tool calling).
- **MCP SDK version.** The design named 2.2.0; this repo starts on 2.3.1, the current release.
