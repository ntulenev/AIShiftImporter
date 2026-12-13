# Roster evaluations

Run `dotnet test src/Importer.Tests --filter FullyQualifiedName~EvaluationTests.ReplayAsync` from the checkout.
The fixtures under recorded-responses are synthetic function calls. Replay exercises the real decoder, tools,
directory checks and publication decision without a network call. The test compares complete row multisets and outcomes.
See `artifacts/evals/offline.json` for per-file measurements. GitHub Actions also includes this file in the importer-checks artifact.

Live evaluation requires a separate shell with OPENAI_API_KEY, AI_EVAL_LIVE=1, AI_EVAL_MAX_DOCUMENTS and
AI_EVAL_MAX_TOKENS set to positive limits. Select only EvaluationTests.LiveAsync. Each request reserves its UTF-8 byte
count plus 1024 for framing and the full output allowance. The runner stops before exceeding that cumulative estimate.
This is a conservative estimate for this text and workbook corpus. Use a provider spending limit for financial control.
Only use non-sensitive fixtures. Live results go to artifacts/evals/live.json.
