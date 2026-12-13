# Paired import benchmark

The [answer key](expected.json) fixes the expected draft rows and business decisions before inference. Only the files in [files](files) go through the upload endpoint. Each mode starts with a fresh calendar and the demo employee directory. Rows are compared as multisets. Unknown values must remain empty.

Cases 01–06 contain complete schedules, including a nonstandard CSV, a workbook with a legend, repeated assignments and an overnight handover. Cases 07–10 need review for different reasons. E999 is absent from the directory, an end time is missing, the workbook has no definition for Z, and the synthetic image needs human confirmation under the current evidence rules. The image is a rendered notice with a slight rotation. It does not test camera noise or handwriting.

The ten files are a small, deliberately selected regression set. The CSV and night workbook also appear in the existing samples. Use a separate representative holdout set before making deployment decisions.

## Additional cases

The [holdout](holdout/expected.json) uses ten separate February schedules. It exercises reordered columns, blank lines, split and overnight shifts, and Unicode punctuation. Four files require review because they contain a tentative assignment, overlapping shifts, an unknown employee or an unspecified start. Score that run with `node evals/benchmark/score.mjs artifacts/benchmark-v2/holdout holdout`.

## Run locally

Start the local Compose PostgreSQL database. The test host creates a new, disposable schema for each mode and sends real multipart HTTP requests through the ASP.NET Core test server. The worker polls the database once a second. Elapsed time covers submission through the final polling response. The runner checks actual database shifts, overnight end dates and each token ledger row.

```powershell
docker compose up -d --wait db
$env:RUN_POSTGRES_TESTS = '1'
dotnet test src/Importer.Tests -c Release --filter FullyQualifiedName~BenchmarkTests.RehearsalAsync
```

The rehearsal sends synthetic replies locally. The following separate command spends money using the existing OPENAI_API_KEY. Review the ten fictional inputs before enabling it. Set AI_BENCHMARK_SAMPLE to first, repeat, validation or holdout. The first three use the original corpus. The last uses the separate February files. Each run creates a marker in its own folder under artifacts/benchmark-v2 to block accidental repetition. Keep that folder intact until the results have been archived.

```powershell
$env:AI_BENCHMARK_SAMPLE = 'first'
$env:AI_BENCHMARK_LIVE = '1'
try {
    dotnet test src/Importer.Tests -c Release --filter FullyQualifiedName~BenchmarkTests.MeasureAsync
} finally {
    Remove-Item Env:AI_BENCHMARK_LIVE, Env:AI_BENCHMARK_SAMPLE
}
node evals/benchmark/score.mjs
```

The runner reserves the serialized request size in bytes plus 1,024 tokens and the maximum output before each sequential call. After the response it charges reported tokens, counting cached input once. The shared limits are 100,000 tokens and USD 0.50 across the run. The guard stops on a failed exchange. Input estimates can differ from provider tokenization. A provider spending limit is the final financial control.

The [standard model rates](https://developers.openai.com/api/docs/models/gpt-5.4-mini) used here are USD 0.75 per million uncached input tokens, USD 0.075 per million cached input tokens and USD 4.50 per million output tokens. Review BenchmarkBudget before any future run. Responses retain only model, status, tool name, arguments and usage. Arguments can quote source documents.
