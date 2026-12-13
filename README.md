# AIShiftImporter

**Turn partner schedules into verified shifts with ASP.NET Core 10, PostgreSQL and a small AI agent.** Upload a file, get an import ID immediately and follow the decision from the original document to the calendar.

AIShiftImporter builds on [SimpleAgent](https://github.com/ntulenev/SimpleAgent) to show how an AI agent fits into a real-world .NET service. C# parses standard CSV files without calling the model. For unfamiliar layouts, the agent extracts shifts and checks employee IDs against PostgreSQL. C# validates the entire schedule before publishing it.

![Weekly staff schedule with local shift times and employee totals](docs/images/schedule.png)

[Run the demo](#run-the-demo) · [HTTP API](#http-api) · [Agent loop](#agent-loop) · [Manual review](#manual-review) · [Billing](#billing) · [Staging](#staging) · [Tests](#tests)

See the [architecture and failure boundaries](docs/architecture.md) and [decision records](docs/decisions.md).

[Offline evaluations](docs/evaluation.md) · [Demo scenarios](docs/demo.md) · [Debugging and OpenTelemetry](docs/debugging.md) · [Production considerations](docs/production.md)

## Live AI benchmark

Of ten fictional schedules, six contained enough information for automatic publication. The CSV reader handled one, the first agent version handled three, and the final GPT-5.4 mini run published **all six eligible schedules (12 shifts)**. The other four went to review as expected.

![Publication decisions by file across the CSV baseline, the original agent and three live runs of the revised agent](evals/reports/gpt-5.4-mini/v2/outcomes.svg)

On ten separate text and CSV files, the service published nine shifts from six files and flagged the four that needed review. The [benchmark report](evals/reports/gpt-5.4-mini/v2/benchmark.md) shows where the intermediate runs fell short, how source checks changed and how to replay the recorded responses without an API key. These small samples illustrate the workflow. Production estimates require representative partner files.

## Run the demo

Install the .NET 10 SDK and Docker with Compose. Run these commands from the repository root in PowerShell 7.

```powershell
docker compose up -d --wait
docker compose run --rm demo
$env:Agent__Enabled = 'false'
dotnet run --project src/AIShiftImporter
```

Open [localhost:5176](http://localhost:5176). The second command loads 30 days of sample activity into an empty database. Skip it to start with just the employee directory. No model calls are needed for the demo. All screenshots below use the seeded database.

1. Select a shift in **Schedule** to see its source file. Use the date picker to move between weeks.
2. Open **Review queue**, select an unresolved number and compare the draft with the original. Correct it or reject the file.
3. In **Import history**, open an AI import to follow its tool calls and verification results.
4. In **Billing**, select 7, 30 or 90 days or enter a custom range.

**This demo has no authentication.** Anyone with access can download original documents, submit new files, approve shifts and trigger paid model calls when enabled. Keep the host on loopback or behind restricted staging access. Use fictional staff data.

### Try a live import

The host reads the same `OPENAI_API_KEY` environment variable as SimpleAgent. With a key present, restart the host after removing the temporary override.

```powershell
Remove-Item Env:Agent__Enabled -ErrorAction SilentlyContinue
dotnet run --project src/AIShiftImporter
```

Upload [duty.txt](samples/duty.txt) for a small request. When AI is disabled or the key is missing, unfamiliar documents go to manual review. Standard CSV still works. A shift that overlaps seeded data will also require review.

| File | What to look for |
| --- | --- |
| [shifts.csv](samples/shifts.csv) | Two overnight shifts. On an empty calendar, the C# reader publishes 24 hours without calling the model. |
| [operations-week.csv](samples/operations-week.csv) | Thirty shifts for the week of December 7, 2026. |
| [unknown.csv](samples/unknown.csv) | E999 is absent from the directory. Neither row is published. |
| [matrix.csv](samples/matrix.csv) | The meaning of `N` is missing. The agent should request clarification. |
| [schedule.xlsx](samples/schedule.xlsx) | The Schedule and Legend sheets together explain which night to use. |
| [duty.txt](samples/duty.txt) | One employee, date and time range in plain English. |

## HTTP API

Send exactly one file in a multipart field named `file`. The API returns **202 Accepted** with `id`, `status: "in_progress"` and a relative `Location` header after PostgreSQL stores the file. The worker runs asynchronously.

```powershell
$api = 'http://localhost:5176/api/imports'
$job = Invoke-RestMethod $api -Method Post -Form @{ file = Get-Item samples/unknown.csv }
do {
    Start-Sleep -Seconds 1
    $result = Invoke-RestMethod "$api/$($job.id)"
} while ($result.status -eq 'in_progress')
$result | Select-Object id, status, stage, pending, method, count, issue
```

| Polling status | Stage | Meaning |
| --- | --- | --- |
| `in_progress` | `Processing` | Queued or being processed. |
| `ok` | `Imported` | Every shift was committed. |
| `failed` | `Pending` | `pending: true`. A person can resolve the file. |
| `failed` | `Failed` | Technical failure. Inspect the issue before resubmitting. |
| `failed` | `Rejected` | An operator closed the import without publishing it. |

An approved pending import keeps its original ID and changes to `ok`. Without a key each upload creates another job. The overlap check prevents duplicate shifts.

For safe delivery retries send an optional `Idempotency-Key` header with 1–128 ASCII letters, digits or `-_.~`. Concurrent requests with the same case-sensitive key, filename and bytes receive the original ID. Poll that ID for the current result. Changing the file under the same key returns **409 Conflict**. The demo uses a single global key namespace.

| Method | Route | Response or action |
| --- | --- | --- |
| POST | `/api/imports` | Submit CSV, TXT, XLSX, JPEG or PNG up to 4 MiB. |
| GET | `/api/imports/{id}` | Status, processing method, issue, rows and evidence timeline. |
| GET | `/api/imports?pending=true&offset=0` | Up to 50 jobs, newest first. Omit `pending` for full history. |
| GET | `/api/imports/{id}/source` | Download the original bytes. |
| POST | `/api/imports/{id}/review` | Send all corrected rows or `{"reject":true}`. Returns 204 or 409 on conflict. |
| GET | `/api/schedule?from=2026-12-07` | Employee directory, overlapping shifts for seven days and pending count. |
| GET | `/api/billing?from=2026-12-01&to=2026-12-31` | Daily usage including zero days. Both dates are inclusive. |
| GET | `/api/settings` | Whether AI processing is enabled. |
| GET | `/health` | Host liveness. |

## How an import moves through the system

The API stores the file in PostgreSQL and returns an import ID. A background worker picks up the file and chooses a reader based on its format.

```mermaid
flowchart TD
    Worker["Import worker"] -->|Standard CSV| CSV["CSV reader"]
    Worker -->|Other formats| Agent["RosterAgent"]
    CSV --> Check{"All shifts verified?"}
    Agent --> Check
    Check -->|Yes| Publish["Publish shifts"]
    Check -->|No| Review["Manual review"]
```

Both readers produce draft shifts. The service publishes the whole file only when every shift passes validation. An operator can [correct and resubmit the batch or reject it](#manual-review).

<details>
<summary>How the worker recovers interrupted imports and prevents duplicates</summary>

[ImportWorker](src/AIShiftImporter/Hosting/ImportWorker.cs) polls the [PostgreSQL queue](src/Persistence/Imports/ImportQueue.cs), which claims one job with `FOR UPDATE SKIP LOCKED`. A claim lasts four minutes. The worker creates a scope for each claim and delegates processing to [ImportProcessor](src/Logic/ImportProcessor.cs), which gives the reader three minutes. After a restart another worker can reclaim an expired lease. An attempt number prevents an older worker from overwriting the result. Three interrupted attempts exhaust the retry budget. A provider error normally ends the job immediately.

[Publication](src/Persistence/Imports/ImportPublisher.cs) locks the import row, verifies every employee against PostgreSQL and checks for overlapping shifts. A short table lock serializes the final overlap check and insert. The database transaction commits the whole batch and status together. Model calls happen outside that transaction.

### How the domain protects an import

Each worker lease creates a [Job](src/Models/Imports/Job.cs) with a read-only upload and a fresh [processing history](src/Models/Imports/ProcessingTrace.cs). The reader and agent receive an [IProcessingAttempt](src/Models/Imports/IProcessingAttempt.cs). They can inspect the file and append observations. Completing the job seals its history, so a retry has its own record of what happened.

The [agent evidence](src/Models/Rosters/RosterEvidence.cs) tracks which employee numbers the directory confirmed across all tool calls. A missing number still requires review if a later call omits it. Drafts retain incomplete values so an operator can see what needs correcting.

An [import decision](src/Models/Imports/ImportDecision.cs) represents a worker result, a correction or a rejection. The [transition](src/Models/Imports/ImportTransition.cs) checks the current stage and lease before creating a [verified roster](src/Models/Rosters/Roster.cs). Each shift has an exact employee number and a valid local interval. The whole batch must pass before publication. If a correction conflicts with the calendar, the original draft and history stay intact.

</details>

### Time and format rules

The built-in CSV contract uses a literal header, four unquoted comma-separated values per row and up to 5,000 shifts.

```csv
employee_id,shift_date,start_time,end_time
E104,2026-12-05,20:00,08:00
E207,2026-12-06,20:00,08:00
```

The date marks the start in local wall time. An earlier end time rolls over to the next day. Equal times require clarification. Adjacent shifts can touch. The calendar assigns the entire shift to its start day and does not apply time-zone or daylight-saving conversions.

![Four hours before midnight and eight hours after midnight form a twelve-hour shift](docs/images/overnight.svg)

## Agent loop

The [CSV parser](src/Documents/Csv/CsvRosterParser.cs) owns the partner header, row structure and size limits. A recognized file with an invalid row goes directly to review. Only an unrecognized format triggers the fallback. The [document reader](src/Logic/RosterDocumentReader.cs) then selects a registered workbook, image or text handler.

The [reader](src/Logic/RosterReader.cs) delegates unfamiliar files to [RosterAgent](src/Agent/RosterAgent.cs). Each step arrives through [IRosterSession](src/Abstractions/IRosterSession.cs) as a typed request to read a worksheet, look up employees, submit a roster or ask for review. The agent runs the requested operation locally and records each response's token usage.

The [OpenAI adapter](src/OpenAI/ResponsesSession.cs) manages HTTP and conversation replay. Its [response decoder](src/OpenAI/ResponseDecoder.cs) validates tool arguments and keeps the reported token counts even when a tool request is malformed. The agent can run against a [typed test double](src/Importer.Tests/Fixtures/TypedModel.cs) without an API key.

In [schedule.xlsx](samples/schedule.xlsx), the Schedule sheet marks two shifts with `N`. The Legend sheet explains when they start and end. Here is one way the agent can resolve both shifts.

```mermaid
sequenceDiagram
    participant M as OpenAI
    participant A as RosterAgent
    participant P as PostgreSQL
    A->>M: Sheet names and tools
    loop For each sheet
        M->>A: table_read
        A-->>M: Sheet contents
    end
    M->>A: lookup_employees
    A->>P: Look up E104 and E207
    P-->>A: Both IDs found
    A-->>M: Verified IDs
    M->>A: submit_roster
```

`submit_roster` returns the proposed shifts, supporting evidence and any open question to the worker. The worker validates the proposal before writing shifts. If the agent reaches its turn limit without a proposal, the file goes to [manual review](#manual-review).

<details>
<summary>Agent implementation, document limits and validation checks</summary>

The implementation adapts SimpleAgent's Responses API loop, function-call handling and bounded Excel reader. The repository builds without a SimpleAgent checkout.

The agent receives only the current document. Text is read as UTF-8. Workbooks are limited to six sheets, 32 MiB expanded and a 16,000-character reading budget including cell overhead. Text files outside the standard CSV contract have a 16,000-character cap. Photos use the model's image input. There is no shell, arbitrary SQL, web browsing or write tool.

The [tool definitions](src/OpenAI/Toolbox.cs) request structured values. An unread sheet, missing evidence, unknown ID, mismatched employee set or stated ambiguity blocks publication. The local text check recognizes IDs in the example format `E` followed by digits. It cannot prove the model interpreted every handwritten time correctly or found every shift for the same employee. Use representative documents to evaluate a new partner format.

</details>

Each proposed row cites a trimmed text line or two worksheet cells with an exact quote. The service checks individual dates and times, repeated assignments and the legend for monthly grids. The current automatic checks support one assignment per line with an ISO date or English month date and explicit HH:mm times, plus monthly grids like the workbook sample. Images and layouts without verifiable evidence require review.

The [roster-v2 instructions](src/OpenAI/Instructions/roster-v2.md) give the model numbered text lines. Blank lines still count toward the physical positions. The [text verifier](src/Models/Rosters/TextAssignments.cs) independently indexes the employee, date and two times on each assignment line. It can restore a misplaced reference only when all assignments match one-to-one and the supplied quotation matches the source, allowing a leading “on” or “for” and a final period to be omitted. An altered time, duplicate assignment or conflicting date blocks automatic publication. Import details show the original and corrected line numbers.

If the model includes a date with a local time, the service checks the date against the shift and its overnight convention before converting the value to HH:mm. The timeline records these conversions, the instruction and tool versions, the model and the run limits. A short HTTP 429 can be retried once. A reclaimed job with a reserved inference session goes to review. Transient publication retries reuse the same decision.

### Import history

The history records the original file, method, timestamps, decision and published row count. The detail view shows observable tool results and the model's source evidence. A manual correction appends a decision to the same timeline.

![History showing CSV, AI, manual review and failed jobs](docs/images/history.png)

![An import detail showing employee lookup, source evidence and the final shift](docs/images/timeline.png)

## Manual review

Open a pending file to inspect the source, fill in missing values or remove a mistaken row. **Approve & publish** submits the full corrected batch to the same validator. A stale approval or conflicting interval returns HTTP 409. **Reject file** closes the case without adding shifts.

The worker and operator use the same [publication result](src/Models/Imports/PublicationResult.cs) to distinguish a committed transaction from a conflict. The [transition plan](src/Models/Imports/TransitionPlan.cs) rejects stale leases before any calendar write. Attempt and turn numbers have separate types so billing cannot accidentally swap them.

![Manual review of a personnel number missing from the directory](docs/images/review.png)

For example, after a partner confirms the correct second employee in `unknown.csv`, send the full replacement to `POST /api/imports/{id}/review`.

```json
{
  "reject": false,
  "rows": [
    { "employeeId": "E104", "date": "2026-12-12", "start": "20:00", "end": "08:00" },
    { "employeeId": "E207", "date": "2026-12-13", "start": "20:00", "end": "08:00" }
  ]
}
```

## Billing

The [token ledger](src/Persistence/Billing/TokenLedger.cs) records each model response before processing the requested tool. The key combines the job, attempt and turn. Saving a turn twice has no effect. A new processing attempt incurs its own usage. Pending, rejected and failed imports keep the tokens already consumed. [Billing reports](src/Persistence/Billing/BillingReports.cs) group those entries by UTC day.

![Daily input and output tokens over the last 30 UTC days](docs/images/billing.png)

The dashboard groups calls by UTC day over 1–366 days. Each call uses the reported total or the sum of both components when available. Calls with no usable total count as missing and contribute no tokens to the chart. If the components exceed a reported total, the chart shows that total as unspecified. The ledger retains the original components. Cached input and reasoning tokens are already included in their respective counts. If a network failure prevents the service from receiving a response, the service cannot recover usage from the request alone.

## Staging

Run [demo-month.sql](scripts/demo-month.sql) with `psql` from a checkout against a dedicated empty PostgreSQL database. The script includes the same numbered migrations as the host. Supply connection settings through standard PostgreSQL client variables or a configured service.

```sh
psql -X -d importer_demo -f scripts/demo-month.sql
```

With the bundled Compose database the equivalent command is `docker compose run --rm demo`. The script creates the schema, directory, source files, shifts, decisions, timelines and token events in one transaction. It uses the current UTC date and the previous 29 days. It does not enqueue work or contact OpenAI. Rerunning the seed returns the existing counts. A database with prior activity and no completed seed is refused.

The seeded history and token counts are synthetic. They appear in the same tables and totals as later imports. Use a separate database for actual cost reporting. To demonstrate a clean import without sample history, point the host at an empty database and let it apply its migrations on startup.

| Environment variable | Default | Purpose |
| --- | --- | --- |
| `Database__ConnectionString` | Local PostgreSQL on port 55436, database `importer_demo` | Override the local demo connection on staging. |
| `OPENAI_API_KEY` | Unset | Server-side bearer credential for OpenAI. |
| `Agent__Enabled` | `true` | Use `false` for an offline demo even when a key is available. |
| `Agent__Model` | `gpt-5.4-mini` | Model supporting the configured Responses tools and image input. |
| `Agent__MaxTurns` | `5` | One to eight requests per attempt, capped at 2,048 output tokens each. |
| `Agent__MaxInputTokens` | `30000` | Cumulative input allowance per session. |
| `Agent__MaxOutputTokens` | `5000` | Cumulative output allowance per session. |
| `Agent__MaxTotalTokens` | `35000` | Combined allowance. A conservative request estimate or overrun sends the job to review. |
| `Retention__Days` | `0` | Original file lifetime in days after a final decision. Zero keeps files indefinitely. |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | unset | Optional OTLP collector URL for [traces and metrics](docs/debugging.md). |
| `AllowedHosts` | Loopback hosts | Set the allowed host name for an isolated staging deployment. |

The initial directory contains eight fictional employees. Replace the sample directory with the appropriate staff records before evaluating other IDs. The host needs schema creation privileges for migrations.

### Original file retention

Set `Retention__Days` to a positive number up to 36,500 to remove old attachments. For example, `30` enables cleanup at startup and hourly for files closed more than 30 full days ago. This permanently clears the original bytes for Imported, Rejected and Failed jobs. Processing and Pending jobs keep their files. An expired detail response includes `sourceExpired: true`, the download returns 404 and the portal displays **Original file expired**.

The schedule, receipt, file hash, billing, drafts and timeline remain available. A replay of the same keyed request returns the old ID without restoring the attachment. Timeline excerpts may include the full text of short notes. Configure separate policies for these records and backups before handling real personnel data.

## Tests

Filter the C# tests by the xUnit `Category` trait. The offline suites run without PostgreSQL or an OpenAI key.

- **Unit** tests use FluentAssertions and strict Moq mocks to check domain rules, routing, worker retries, cancellation and agent decisions.
- **Component** tests exercise the dependency registrations and run the importer against scripted model responses over an in-memory HTTP handler.
- **Architecture** tests check project references, compiled dependencies and allowed packages. The [browser dependency test](tests/architecture/modules.test.mjs) checks page boundaries and module cycles.
- **Integration** tests start ASP.NET Core with AI disabled and isolate each test in a temporary PostgreSQL schema. They cover upload validation, HTTP polling, competing approvals, stale workers, overlap prevention and UTC billing.

```powershell
dotnet build src/AIShiftImporter.slnx -c Release
dotnet test src/Importer.Tests -c Release --filter "Category=Unit"
dotnet test src/Importer.Tests -c Release --filter "Category=Component"
dotnet test src/Importer.Tests -c Release --filter "Category=Architecture"
pwsh src/build/verify-rules.ps1

# Run all categories and collect line and branch coverage.
docker compose up -d --wait
$env:RUN_POSTGRES_TESTS = '1'
dotnet test src/Importer.Tests -c Release --collect:"XPlat Code Coverage" --results-directory artifacts/coverage
```

Coverlet writes `coverage.cobertura.xml` to a new subdirectory of `artifacts/coverage` for each run. To measure offline coverage, add `--filter "Category!=Integration"` to the last command.

The [build rules](src/build/AgentRules) check XML documentation, configuration access, logging dependencies, named limits and member order. `SAG008` enforces one type declaration per handwritten file. `SAG009` flags concrete service registrations and lookups. The [DI tests](src/Importer.Tests/Architecture/DependencyTests.cs) check constructor dependencies and service lifetimes with both agent settings.

### Continuous integration

The [Importer checks workflow](.github/workflows/importer.yml) runs on pushes to `main` and `feature/**`, pull requests to `main` and manual dispatch. It builds the solution, checks formatting and analyzer diagnostics, checks browser types and dependencies, and runs all test suites against an isolated Compose database. Model access stays disabled. The workflow retains Cobertura coverage, TRX results and failed browser traces for seven days.

### Portal tests

Run `npm ci` and `npm run typecheck` to check the browser modules with strict JSDoc types. The [contract samples](tests/contracts/portal.json) are checked against the C# transport serializers and the client types. The application serves JavaScript directly.

The [client tests](tests/client) use Node.js 24 and run without a browser, database or installed npm packages. Run `npm run test:client` to check API requests, weekly shift totals, UTC billing periods, chart scaling, source previews and late review responses.

The [Playwright tests](tests/e2e) run the portal in headless Chromium. Each test starts the Release build on a random loopback port with AI disabled and creates its own PostgreSQL schema in the Compose database. The test removes that schema on teardown. The agent timeline and billing scenarios use fixture records. No API key is required.

```powershell
npm ci
npx playwright install chromium
docker compose up -d --wait db
npm test
```

Use `npm run test:e2e` to run just the browser suite. It covers CSV uploads, automatic status updates, overnight shifts, manual corrections and rejections, history pagination, UTC billing, connection recovery and navigation at a mobile viewport width. Playwright saves traces for failed tests under `artifacts/playwright`.

### Visual checks

The [visual comparison](tests/visual/compare.mjs) uses fixed API responses and a fixed clock in Chromium. It captures the schedule, upload dialog, history, review queue, review details and billing at seven widths from 390 to 1440 pixels. Run both commands on the same machine with the same browser version and fonts.

```powershell
# Record the reference images before editing the portal.
npm run test:visual -- --record

# Compare the updated portal against those 42 images.
npm run test:visual
```

The reference and current screenshots stay under `artifacts/visual`. A mismatch reports the viewport width and screen name.

## Code map

| Location | Responsibility |
| --- | --- |
| [AIShiftImporter](src/AIShiftImporter) | [HTTP routes](src/AIShiftImporter/Routing) for imports, review, schedule, billing and settings, multipart validation, DI and the hosted worker |
| [Portal](src/AIShiftImporter/wwwroot) | [Workspace](src/AIShiftImporter/wwwroot/workspace.js) composition, [API clients](src/AIShiftImporter/wwwroot/api), [navigation and timers](src/AIShiftImporter/wwwroot/shared) and [styles](src/AIShiftImporter/wwwroot/styles) |
| [Schedule](src/AIShiftImporter/wwwroot/schedule) | Weekly totals and grouping by local start date, filters and calendar rendering |
| [Imports](src/AIShiftImporter/wwwroot/imports) | Uploads, history, polling, source previews, timeline and review decisions |
| [Billing](src/AIShiftImporter/wwwroot/billing) | UTC periods, daily token totals, chart and table |
| [Models](src/Models) | Import decisions, roster validation and usage records |
| [Abstractions](src/Abstractions) | Queue, reader, agent, directory, publication, queries and billing contracts |
| [Logic](src/Logic) | Import processing, reader selection and manual review decisions |
| [Documents](src/Documents) | CSV parsing, workbook limits, image signatures and text decoding |
| [Agent](src/Agent) | Bounded agent loop, [session selection](src/Agent/Sessions), [tool dispatch and execution](src/Agent/Tools) and [per-turn accounting](src/Agent/Accounting) |
| [Transport](src/Transport) | HTTP request and response types, polling status and JSON projections |
| [OpenAI](src/OpenAI) | Responses API transport, tool definitions, message decoding and replay |
| [Persistence](src/Persistence) | PostgreSQL [imports](src/Persistence/Imports), [schedule](src/Persistence/Schedule), [employees](src/Persistence/Employees), [billing](src/Persistence/Billing), migrations and connection management |
| [Importer.Tests](src/Importer.Tests) | [Unit](src/Importer.Tests/Unit), [component](src/Importer.Tests/Component), [architecture](src/Importer.Tests/Architecture) and [database-backed](src/Importer.Tests/Integration) scenarios |
