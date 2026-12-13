# Verifying shifts against the original schedule

**13 December 2026 · GPT-5.4 mini · 20 fictional files · Four live runs**

The [original agent](../benchmark.md) extracted every expected draft row, yet coordinators still had to check three complete schedules because the agent cited the wrong source lines. On the same ten files, the final run published **six schedules and 12 shifts**, up from three schedules and six shifts. All four files requiring human judgment remained in review.

![Publication decisions by input file for each run on the original set](outcomes.svg)

## Live results

Each run started with an empty calendar and a known employee directory. We submitted the files through the API with the CSV reader alone, then repeated the uploads with the agent enabled. Standard CSV bypassed the model in every run. Each link opens the measurements for individual files.

| Run | Correct decisions | Matching draft rows | Files published | Shifts published | Files in review | Calls | Tokens | Estimated USD |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| [Original agent](../metrics.json) | 7/10 | 17/17 | 3 | 6 | 7 | 24 | 14,642 | 0.01745025 |
| [V2 first](first/metrics.json) | 8/10 | 13/17 | 4 | 8 | 6 | 24 | 16,012 | 0.01910775 |
| [V2 repeat](repeat/metrics.json) | 9/10 | 15/17 | 5 | 10 | 5 | 24 | 16,020 | 0.01914375 |
| [V2 holdout](holdout/metrics.json) | 10/10 | 15/15 | 6 | 9 | 4 | 18 | 12,009 | 0.01574175 |
| [V2 final](validation/metrics.json) | 10/10 | 17/17 | 6 | 12 | 4 | 24 | 15,942 | 0.01879275 |

The [original set](../../../benchmark/expected.json) includes a standard CSV that accounts for two of the 17 rows. The CSV reader alone published that file and sent the other nine for review. We compare employee ID, local date, start and end as recorded by the application, including blanks in incomplete drafts. Duplicate rows count separately. A correct decision matches the expected publication or review status. We also check every published row against the answer key. No run published an unexpected shift.

## What changed

1. **Text references.** The [new instructions](../../../../src/OpenAI/Instructions/roster-v2.md) give the model numbered lines, including headers and blanks. For a misplaced reference, the service can recover the location only if it can match the assignments one-to-one and verify the quotation. In the first two runs, the partner CSV and both notes passed without any citation repair. Replaying the original replies with the new checks also recovered all three schedules.
2. **Excel timestamps.** The first two runs used [v1.10.1](https://github.com/ntulenev/AIShiftImporter/tree/v1.10.1). In [file 03](first/responses/03-night.xlsx.json) the model supplied dated times instead of HH:mm and used worksheet row numbers. File 04 also contained dated times in the first run. The service held these files for review, accounting for the difference between the two runs.
3. **Local time validation.** In [v1.10.2](https://github.com/ntulenev/AIShiftImporter/tree/v1.10.2) the service checks any supplied date against the shift day and the overnight rule before extracting the local time. A nonzero worksheet line must match the row of both cited cells. In the [final run](validation/live.json) the service normalized two rows in file 04. An unknown employee, a missing end time, a missing workbook legend and an image still required review.

## Separate schedules

We fixed the [holdout answer key](../../../benchmark/holdout/expected.json) before the live runs. The ten February files included reordered CSV columns, blank lines, split shifts and overnight duty. The service published nine shifts and flagged a tentative assignment, an overlap, an unknown employee and a missing start time. This run preceded the Excel change and contained only text and CSV files.

The four V2 runs used **90 calls and 59,983 tokens** on `gpt-5.4-mini-2026-03-17`. The estimated cost was **$0.072786** at [OpenAI's standard rates](https://developers.openai.com/api/docs/models/gpt-5.4-mini), excluding the original agent run. Repeated runs reuse the same files. These small, deliberately chosen samples cannot establish a production error rate or predict performance on new workbook layouts.

## Replay without a model key

From the repository root, run the five captured sets through the current worker and PostgreSQL. The tests compare the resulting drafts, decisions and persisted shifts with the answer keys. Historical measurements above stay fixed as the verifier evolves.

```powershell
docker compose up -d --wait db
$env:RUN_POSTGRES_TESTS = '1'
dotnet test src/Importer.Tests -c Release --filter FullyQualifiedName~BenchmarkTests.Replay
```

To audit a recorded run without starting the service, run `node evals/benchmark/score.mjs evals/reports/gpt-5.4-mini/v2/validation validation`. The scorer checks file hashes, token counts and costs. Regenerate the chart with `node evals/benchmark/charts.mjs`. The [benchmark guide](../../../benchmark/README.md) describes the separate, paid live procedure.
