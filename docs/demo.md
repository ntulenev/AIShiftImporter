# Three offline demonstrations

Follow [Run the demo](../README.md#run-the-demo) with the agent disabled. Use a fresh local database without the optional month of history for the first two scenarios. Use a separate seeded instance for the third.

## A partner retries a delivery

```powershell
$api = 'http://localhost:5176/api/imports'
$headers = @{ 'Idempotency-Key' = 'partner-a.week-49.v1' }
$file = Get-Item samples/shifts.csv
$first = Invoke-RestMethod $api -Method Post -Headers $headers -Form @{ file = $file }
$second = Invoke-RestMethod $api -Method Post -Headers $headers -Form @{ file = $file }
$first.id -eq $second.id
Invoke-RestMethod "$api/$($first.id)"
```

The comparison returns true. Poll the last URL until the stage becomes Imported. Open December 5 and 6, 2026 on the calendar. Each night ends at 08:00 the following day. Billing has no new calls. Sending different bytes under that key returns HTTP 409.

## A coordinator resolves an unknown employee

Upload [unknown.csv](../samples/unknown.csv) with the portal. Open Review queue and compare E999 with the directory. The whole batch stays pending. Reject the file to close it without changing the schedule. To demonstrate approval instead, correct the personnel number and select non-overlapping dates for the complete batch.

## Follow an agent decision

Open Import history on a seeded instance and select an AI upload. Read the lookup result, source excerpt and final outcome. Open Billing for the same UTC day, which also includes unsuccessful calls with reported usage. For a reproducible extraction from the current code, run the [replay suite](../evals/reports/README.md) and inspect [the scripted workbook steps](../evals/recorded-responses/schedule.json).
