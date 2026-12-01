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
| `contracts/openapi.v1.source.json` | The CheapHours commit and SHA-256 the copy was taken from |
| `openspec/` | Specs and changes (local only, git-ignored): `changes/` holds the active change, `specs/` the accepted specs |
| Notion: *CheapHours: System Design*, section "AI agent layer" | The original design |
| CheapHours repo, `AGENTS.md` | The core's status; which `/v1` endpoints are live |

## Status

**Next:** build order step 2, the seven MCP tools (`add-mcp-tools`), is implemented, its gate is green and all seven
tools work from Claude Desktop; a pull request, then archiving. Then step 3, confirmation.

### Done

- **Skeleton:** `CheapHours.Assistant.slnx`, .NET 10, warnings are errors, central package versions,
  xUnit v3 on Microsoft.Testing.Platform; every project commits `packages.lock.json`; `NuGetAudit` (all, low)
  fails the restore on a vulnerable package; `ContinuousIntegrationBuild` on GitHub Actions.
- **Contract sync:** `contracts/openapi.v1.json` is a byte-for-byte copy (LF everywhere) of CheapHours's contract at
  the commit recorded in `contracts/openapi.v1.source.json` (repository, commit, path, SHA-256).
  `scripts/sync-contract.sh [checkout]` copies from the checkout's `HEAD`, refuses uncommitted contract changes and
  changes nothing on failure. `ContractSourceTests` fail on a hand edit, naming both hashes and the script. Synced at
  CheapHours `4600638`, which added `POST /v1/goals/{id}/cancel`, `cancelledAt` on goals and `PlanStatus.Cancelled`.
- **Typed CheapHours client (`CheapHours.Assistant.Api`, hand-written):**
  - `CheapHoursReadClient` (ten `read` calls, read key only) and `CheapHoursExecuteClient` (confirm a plan, send a
    device command, cancel a goal; execute key only, or `NotConfigured` with no request when it is absent), each a typed
    `HttpClient` registered by `AddCheapHoursApi` with `X-Api-Key` redacted from its logs.
  - One send path: `ApiResult<T>` (`Ok` / `Failed`), never an exception except the caller's cancellation;
    `ApiProblem` with one `ProblemKind` per `x-problem-types` entry (exact URI) plus `Unknown`, `UnexpectedResponse`
    (status only, never the body), `Unreachable` (timeout, refused connection) and `NotConfigured`; status, title,
    detail, `traceId`, validation errors, `Retry-After` (seconds or HTTP date on the injected clock), and on 401/403
    the key's setting name.
  - Typed ids (`dev_`, `goal_`, `plan_`, `cmd_` and the contract's characters), `IdempotencyKey` (UUID v7, 1–255
    visible ASCII) on every POST, UTC times on the wire and in results, tolerant enums (unknown names read as
    `Unknown`, which is never written), strict reading of required and non-nullable members, unknown members skipped.
  - `CheapHoursApiOptions` (`BaseUrl`, `ReadApiKey`, optional `ExecuteApiKey`, `Timeout` 1–60 s, default 10 s),
    validated at startup: https except to loopback, keys of visible ASCII; messages name the setting, never a value.
- **MCP server host:** stdio (default; logs to standard error) and Streamable HTTP on `/mcp` (stateful
  sessions, for elicitation) with `/health/live`; server name `cheaphours-assistant`; tools discovered
  from the assembly. Both transports register the API clients; invalid settings exit with code 3 and the
  setting names on standard error, with nothing on standard output.
- **The seven MCP tools (`McpServer/Tools`, change `add-mcp-tools`, not archived yet; checked by hand in Claude Desktop):**
  - `list_devices`, `get_device_status`, `get_price_outlook` (DE-LU, at most 7 days, summary via the pure
    `PriceOutlook`), `explain_savings` (read-only); `propose_charging_plan` (creates a goal or changes one into a new
    draft; not read-only, not destructive); `confirm_charging_plan` and `cancel_charging` (destructive; they check the
    id and refuse, taking no client, until step 3). All four hints on every tool, `openWorldHint` false.
  - Static tool classes with DI-injected parameters; only `CheapHoursReadClient` and `TimeProvider`. Shared
    `ToolResults` (success, argument errors, problems as `isError` text), `ToolText` (UTC with Berlin time; the zone
    falls back to `W. Europe Standard Time`, as `InvariantGlobalization` leaves no ICU on Windows), `ToolArguments`
    (typed ids, times with `Z` or an offset, ranges), `Paging` (cursor with a cap).
- **Tests:**
  - Contract tests against `contracts/openapi.v1.json`: every call matches its operation by method and path and
    carries the key of its scope; every POST sends `Idempotency-Key`; every contract operation has a call or an
    `Unused` reason (a planted extra operation fails, naming it); every record matches its schema (planted
    `powerKw` and non-nullable `powerW` records fail); every problem type has its own kind.
  - The clients against `CheapHoursFake` (WireMock, samples in `tests/CheapHours.Assistant.Tests/Api/Samples`):
    each call, paging, UTC query times, timeouts, refused connections, HTML 502s, unreadable bodies, validation
    errors, `Retry-After`, cancellation, the missing execute key.
  - `ApiKeySecrecyTests`: random keys, logging at Trace, no key in any log entry, problem or exception.
  - Transport option parsing; a real MCP client over Streamable HTTP in process; startup without settings.
  - Tools through a real `McpClient` (`McpToolHarness`, both keys configured) against `CheapHoursFake`: every spec
    scenario, read key only, no request for refused arguments or write tools; the exact tool list with hints,
    descriptions and required arguments (`McpServerHttpTests`); the built dll on stdio with Trace logging, every
    stdout line JSON-RPC and no key in stderr (`McpServerStdioTests`); `ToolShapeTests` (no tool takes the execute
    client, write tools take no client).

- **CI (GitHub Actions):** `ci.yml` (`lint`: actionlint from an image pinned by digest; `test`: locked restore,
  Release build, all tests, TRX kept 14 days even on failure; `contract`: the copy compared byte for byte with the
  recorded CheapHours commit, the record's repository and commit validated before use, a sparse checkout without
  credentials), `contract-freshness.yml` (weekly and by hand, against CheapHours's `main`, read-only), `codeql.yml`
  (C#, manual build as CI builds it, `security-events: write` in its job only) and `dependabot.yml` (NuGet and
  Actions, weekly, grouped). The default token is `contents: read`; no repository secret; pull-request runs are
  cancelled by a newer push. `WorkflowPolicyTests` (copied from CheapHours) check every workflow: actions pinned to a
  40-hex SHA with a `# v…` comment, workflow permissions exactly `contents: read`, `timeout-minutes` on every job, no
  `pull_request_target`; each rule proven by a planted workflow.

### Left to build

- Confirmation for write tools (plan id, elicitation, `execute` key only there).
- Agent host on `Microsoft.Extensions.AI` with Claude and Ollama.
- Evaluation harness (20 scenarios, traps included), results in the README.
- ADR-007 and an audit log with trace ids.

## Commands

```
dotnet restore --locked-mode     # what CI restores; fails when a lock file is stale or a package is vulnerable
dotnet build                     # must report 0 warnings
dotnet test                      # all tests (no Docker needed)
dotnet test --project tests/CheapHours.Assistant.Tests --filter-class "*ContractOperationTests"   # one class (MTP/xUnit v3 syntax)
scripts/sync-contract.sh ../cheaphours        # copy the contract from a CheapHours checkout and record its source (ask first)
dotnet user-secrets set --project src/CheapHours.Assistant.McpServer "CheapHours:ReadApiKey" "<read key>"
DOTNET_ENVIRONMENT=Development dotnet run --project src/CheapHours.Assistant.McpServer -- --transport http --urls http://localhost:5100
DOTNET_ENVIRONMENT=Development dotnet run --project src/CheapHours.Assistant.McpServer --no-build -- --transport stdio
MSYS_NO_PATHCONV=1 docker run --rm -v "$(pwd -W):/repo" -w /repo rhysd/actionlint:1.7.12 -color   # lint the workflows (Git Bash; elsewhere "$PWD")
dotnet test --project tests/CheapHours.Assistant.Tests --filter-class "*WorkflowPolicyTests"   # pinned actions, least privilege, time limits
git -C ../cheaphours show main:docs/api/openapi.v1.json | cmp contracts/openapi.v1.json -   # what contract-freshness.yml checks
openspec validate --all --strict               # check all changes and specs
openspec status --change <name>                # artifact progress
```

## Workflow

Spec-driven, as in the CheapHours repo: one OpenSpec change per feature, with a human review between each step.

1. `/opsx:propose`: write proposal, specs, design and tasks. **Stop for review.**
2. `/opsx:apply`: implement tasks in order; tick each in `tasks.md` and update Status above.
3. Gate: `dotnet restore --locked-mode && dotnet build && dotnet test` green plus the change's own acceptance checks.
   **Stop for review.**
4. `/opsx:archive`: specs move into `openspec/specs/`; move the feature to "Done" above.

If a decision changes during implementation, update the spec and design first (`/opsx:update`), then the code.
`openspec/` and the OpenSpec tooling (`.claude/commands/opsx/`, `.claude/skills/openspec-*`, `.agents/`) are local
only: git-ignored and never committed.

## Package versions

Pinned in `Directory.Packages.props`. `Microsoft.*` 10.0.x packages match the installed runtime patch (10.0.12).
Every project commits a `packages.lock.json`: after changing a version, run `dotnet restore` once and commit the lock
files (CI restores with `--locked-mode`).

| Package | Version | Used by |
|---|---|---|
| Microsoft.Extensions.Http | 10.0.12 | Api (typed `HttpClient`s, header redaction) |
| Microsoft.Extensions.Options.ConfigurationExtensions | 10.0.12 | Api (binding and validating `CheapHours:*`) |
| ModelContextProtocol.AspNetCore | 2.3.1 | McpServer |
| Microsoft.AspNetCore.TestHost | 10.0.12 | Tests (the server on `TestServer`) |
| Microsoft.AspNetCore.WebUtilities | 10.0.15 | Tests, not used directly: lifts WireMock's transitive 2.3.0 (GHSA-6527-9fp8-r4x6) |
| ModelContextProtocol | 2.3.1 | Tests (a real `McpClient`) |
| WireMock.Net.Minimal | 2.19.0 | Tests (the faked CheapHours API) |
| xunit.v3 | 4.0.2 | Tests |

The workflows pin by commit SHA with the version in a comment: `actions/checkout` v7.0.1, `actions/setup-dotnet`
v6.1.0, `actions/upload-artifact` v7.0.2, `github/codeql-action` v4.39.3; and `rhysd/actionlint:1.7.12` by digest.
These are the pins CheapHours uses.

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
- Updating `contracts/openapi.v1.json` (it must match the CheapHours repo; only through `scripts/sync-contract.sh`).
- Committing, pushing, creating branches or PRs. Commit messages are one compact line that says only
  what the commit completes and carry no co-author trailer.

**Never**
- Reference CheapHours code or its database; the `/v1` API is the only way in.
- Let a write tool run without the user's confirmation, or use the `execute` key outside confirmation.
- Delete or skip a failing test to get green.
- Commit anything under `openspec/` or the OpenSpec tooling (`.claude/commands/opsx/`, `.claude/skills/openspec-*`,
  `.agents/`).
