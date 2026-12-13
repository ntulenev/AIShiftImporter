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
