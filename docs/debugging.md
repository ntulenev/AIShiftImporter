# Investigate one import

Start with the ID from the receipt. Poll `GET /api/imports/{id}` and open that entry in Import history. The processing timeline records observable tool calls, quoted evidence and validation outcomes. A manual correction keeps the same ID.

| Symptom | First check |
| --- | --- |
| Long wait in Processing | Compare ready jobs and queue wait with worker logs and lease expiry. |
| No agent calls | Check the CSV header, agent availability, token reservation and previous-session warning. |
| Pending after employee lookup | Confirm the exact ID, evidence coordinates, template and possible overlaps. |
| Technical failure | Check the logged fault category and provider status. Never log credentials or the uploaded document. |
| Usage differs from published shifts | Include pending and rejected files in the UTC interval. A missing provider response can leave the total unknown. |

## Local OpenTelemetry

Run these commands in the shell that will start the host.

```powershell
docker compose --profile telemetry up -d --wait db dashboard
docker compose logs dashboard
$env:OTEL_EXPORTER_OTLP_ENDPOINT = 'http://localhost:18889'
$env:Agent__Enabled = 'false'
dotnet run --project src/AIShiftImporter
```

Open the dashboard login URL from the container log on localhost port 18888. Keep its token private. The host enables OTLP tracing and metrics when the endpoint is configured. Restart without the endpoint to disable export.

Find the consumer span by its `import.id` attribute. The producer saves the W3C parent with the queue row. Follow `import.enqueue` to `import.process`, then `import.publish` and `import.validate`. An enabled agent also emits `agent.session`, `model.request`, `employees.lookup` and `billing.record`. Failed calls can have no corresponding ledger row.

The gauge `import.queue.ready` samples claimable jobs about every ten seconds during polling. `import.queue.wait` measures age since initial acceptance at each claim. `import.duration` measures execution per attempt. Both use seconds. `import.model.errors` and `import.model.tokens` count provider errors and reported tokens. Reconcile against PostgreSQL for accounting.
