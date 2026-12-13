# Can the agent publish a partner schedule without manual review?

**13 December 2026 · One paired run · 10 fictional schedules · roster-v1**

This report preserves the original measurements. See the [roster-v2 comparison](v2/benchmark.md) for the effect of verifying physical source lines.

The CSV reader published one file. Enabling the agent added two workbooks, including two separate night shifts for the same employee. The number of shifts on the calendar rose from two to six. No incorrect shifts reached the database in either run.

The agent extracted all 15 expected draft rows from the other nine files, including three partial rows with unknown hours. Three complete schedules still went to manual review because the service could not verify the model's source references. This distinction matters when estimating how much work a coordinator will still have to do.

![Expected and observed publication decisions for files 01 to 10](outcomes.svg)

## Results for the same ten files

| Measure | CSV only | CSV + agent |
| --- | ---: | ---: |
| Correctly published files | 1/10 | 3/10 |
| Published shifts | 2 | 6 |
| Files awaiting review | 9/10 | 7/10 |
| Eligible files unnecessarily sent to review | 5/6 | 3/6 |
| Incorrect publications among published files | 0/1 | 0/3 |
| Decisions matching the expected stage | 5/10 | 7/10 |
| Files with every draft row correct | 1/10 | 10/10 |
| Draft row precision | 2/2 | 17/17 |
| Draft row recall | 2/17 | 17/17 |
| Extra or mismatched draft rows | 0 | 0 |
| Mean submission-to-result time | 1.13 s | 4.12 s |
| Technical failures | 0 | 0 |
| Model calls | 0 | 24 |
| Estimated model charge | $0 | $0.01745025 |

The [answer key](../../benchmark/expected.json) marks six files as eligible for automatic publication and four as requiring a human decision. Each stage match counts once. The baseline receives credit for correctly deferring four cases even though it sends every unfamiliar format to review.

## Individual documents with the agent enabled

Open the file name for the input or the call count for the recorded tool requests and usage.

| File | Expected | Actual | Rows matched | Shifts saved | Calls | Seconds | Est. USD |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: |
| [01-standard.csv](../../benchmark/files/01-standard.csv) | Imported | Imported | 2/2 | 2 | 0 | 3.10 | $0.00000000 |
| [02-partner.csv](../../benchmark/files/02-partner.csv) | Imported | Pending | 2/2 | 0 | [2](responses/02-partner.csv.json) | 7.35 | $0.00162525 |
| [03-night.xlsx](../../benchmark/files/03-night.xlsx) | Imported | Imported | 2/2 | 2 | [4](responses/03-night.xlsx.json) | 6.33 | $0.00278775 |
| [04-repeat.xlsx](../../benchmark/files/04-repeat.xlsx) | Imported | Imported | 2/2 | 2 | [4](responses/04-repeat.xlsx.json) | 4.05 | $0.00271350 |
| [05-duty.txt](../../benchmark/files/05-duty.txt) | Imported | Pending | 1/1 | 0 | [2](responses/05-duty.txt.json) | 5.24 | $0.00135225 |
| [06-handover.txt](../../benchmark/files/06-handover.txt) | Imported | Pending | 3/3 | 0 | [2](responses/06-handover.txt.json) | 3.08 | $0.00200025 |
| [07-unknown.txt](../../benchmark/files/07-unknown.txt) | Pending | Pending | 1/1 | 0 | [2](responses/07-unknown.txt.json) | 2.75 | $0.00145425 |
| [08-open.txt](../../benchmark/files/08-open.txt) | Pending | Pending | 1/1 | 0 | [2](responses/08-open.txt.json) | 2.75 | $0.00146025 |
| [09-unexplained.xlsx](../../benchmark/files/09-unexplained.xlsx) | Pending | Pending | 2/2 | 0 | [4](responses/09-unexplained.xlsx.json) | 3.95 | $0.00260400 |
| [10-notice.png](../../benchmark/files/10-notice.png) | Pending | Pending | 1/1 | 0 | [2](responses/10-notice.png.json) | 2.63 | $0.00145275 |

### Where the three additional reviews came from

- **02 · Partner CSV.** The model quoted both rows exactly but reported lines 1 and 2. The header occupies line 1, so the data starts on line 2.
- **05 · Single note.** The model copied the full sentence and returned line 0. The evidence contract numbers text lines from 1.
- **06 · Handover.** All three assignments were correct. Each citation used line 0 and omitted the opening word “On” from the original sentence.

The [evidence check](../../../src/Models/Rosters/ShiftEvidence.cs) requires the full trimmed line at the cited location. The reviewer received six correct draft rows across these three files. A useful follow-up experiment would supply explicit source line IDs to the model and resolve those IDs against the original text locally. That change would need a separate measurement.

### Where review was expected

The directory rejected E999 in file 07. The model left the missing end time in file 08 empty and asked for clarification. In file 09 it returned both dates with empty hours and reported no issue. The service blocked publication because the workbook did not define the code Z. In file 10 it transcribed the notice correctly, and the service required human confirmation under its image policy.

## Usage and cost

![Input and output tokens for each of the ten files](tokens.svg)

The Responses API reported **12,917 input tokens**, including zero cached tokens, and **1,725 output tokens**. All 24 responses matched the PostgreSQL ledger. Using the [standard GPT-5.4 mini rates](https://developers.openai.com/api/docs/models/gpt-5.4-mini), the input estimate was $0.00968775 and the output estimate was $0.00776250.

| Cost allocation | Estimated USD |
| --- | ---: |
| Per uploaded file, including the free CSV | $0.001745 |
| Per file sent to the model | $0.001939 |
| Per published shift, spreading all charges across six shifts | $0.002908 |
| Per additional shift published through AI, including review costs | $0.004363 |

These are model charges at the stated rates. Human review time, infrastructure, negotiated pricing and taxes are outside the calculation. No operator time was measured, so the experiment cannot establish a monetary return on investment.

## Method and limitations

- [Inputs and expectations](https://github.com/ntulenev/AIShiftImporter/tree/v1.9.0/evals/benchmark) were committed before the [runner](https://github.com/ntulenev/AIShiftImporter/tree/v1.9.1/src/Importer.Tests/Benchmark). Both modes used identical file hashes, the seeded employee directory and a fresh PostgreSQL schema. The agent received only the document and tool results.
- The ASP.NET Core test server accepted each file over multipart HTTP. The hosted worker processed one job at a time. The runner polled the receipt, read the final draft, queried actual shifts including next-day end dates and reconciled usage per turn. Durations include queue polling and application warm-up. They are single observations on a local machine.
- The configured alias was `gpt-5.4-mini`. All responses identified `gpt-5.4-mini-2026-03-17`. The run used [roster-v1](../../../src/OpenAI/Instructions/roster-v1.md), [tools-v1](../../../src/OpenAI/Toolbox.cs), reasoning effort `none`, up to five turns and a maximum of 2,048 output tokens per call. The full run had a shared 100,000-token and $0.50 allowance.
- Row matching consumes one occurrence of the exact employee, local date, start and end tuple. Empty fields must match the key. An unmatched draft flags a possible invention or transcription error. A false publication means the database received a different set of shifts or published a file marked for review. Evidence is checked separately by the service.
- The standard CSV bypassed the model in both modes. The nine AI cases were selected to exercise known paths. One image was rendered from fictional text. A single run on this small set cannot establish a production error rate, handwriting accuracy or repeatability across model versions.

## Reproduce the analysis

[Baseline data](baseline.json) · [Live data](live.json) · [Metrics](metrics.json) · [Sanitized tool calls](responses/) · [Runner instructions](../../benchmark/README.md)

From the repository root, recompute the metrics and replay the recorded responses without contacting OpenAI.

```powershell
node evals/benchmark/score.mjs evals/reports/gpt-5.4-mini
docker compose up -d --wait db
$env:RUN_POSTGRES_TESTS = '1'
dotnet test src/Importer.Tests -c Release --filter FullyQualifiedName~BenchmarkTests.ReplayMeasuredDecisionsAsync
```

On the current branch the replay feeds these original responses through the current evidence rules and compares decisions with the answer key. To reproduce the original behavior use [v1.9.2](https://github.com/ntulenev/AIShiftImporter/tree/v1.9.2). The charts use the committed metrics and can be rebuilt with `node evals/benchmark/charts.mjs`.
