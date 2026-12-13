# AIShiftImporter

A .NET 10 example of a [C# service with an embedded LLM agent](https://ntulenev.com/public-notes/csharp-and-llm-ru). The built-in reader handles known CSV files. A bounded agent reads other documents, checks personnel numbers against PostgreSQL and proposes shifts. The application validates every shift before publishing the batch.

```powershell
docker compose up -d --wait
dotnet run --project src/AIShiftImporter
```

Set `OPENAI_API_KEY` in the host environment to enable OpenAI. Without a key, unfamiliar files go to manual review.

```powershell
$api = 'http://localhost:5176/api/imports'
$job = Invoke-RestMethod $api -Method Post -Form @{ file = Get-Item samples/shifts.csv }
Invoke-RestMethod "$api/$($job.id)"
```

Run `dotnet test src/AIShiftImporter.slnx` for offline tests and `pwsh src/build/verify-rules.ps1` for build rule probes.

## Operator workspace

Open [AIShiftImporter](http://localhost:5176) and import [operations-week.csv](samples/operations-week.csv).
Select December 7, 2026 in the date picker to see the shifts.

![Weekly shift schedule](docs/images/schedule.png)

The **Review queue** keeps the original file and incomplete rows together. **Import history** shows the processing method and the evidence behind each decision.

To exercise the hosted service and PostgreSQL together, start Compose and set `RUN_POSTGRES_TESTS=1` before running `dotnet test src/AIShiftImporter.slnx`. Each integration test uses its own schema. Model access is disabled during these tests.

## Billing

Open **Billing** or call `GET /api/billing?from=2026-12-01&to=2026-12-31`. The response includes all UTC days in the range. Each model response contributes usage even when a file needs review. CSV parsing and manual corrections do not call the model.
