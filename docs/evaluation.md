# Evaluating shifts and token use

For the paired experiment with actual provider calls, see the [live AI benchmark](../evals/reports/gpt-5.4-mini/benchmark.md). The five cases below exercise the separate scripted test suite.

Run the [offline suite](../evals/reports/README.md), then run `node evals/report.mjs` to aggregate the JSON. The corpus uses five synthetic documents and scripted tool responses. The measurements below check the application behavior for those responses. Measuring a model requires a separate live run and a representative holdout set.

| Document | Expected and observed | Matched draft rows | Published | Turns | Fixture tokens |
| --- | --- | ---: | ---: | ---: | ---: |
| Standard CSV | Imported | 2 | 2 | 0 | 0 |
| Workbook with legend | Imported | 2 | 2 | 4 | 492 |
| English duty note | Imported | 1 | 1 | 2 | 246 |
| Missing hours | Pending | 0 | 0 | 2 | 246 |
| Unknown employee | Pending | 1 | 0 | 2 | 246 |

All five decisions and draft multisets matched. Row precision and recall were both 6/6, including the draft retained for correction. Zero of three automatic publications were incorrect. Two of five files required review. Ten fixture responses account for 1,230 synthetic tokens or 246 per published shift, including review work. Offline replay incurs no provider charge.

A match uses the exact employee, local start date, start and end times. Every match consumes one expected row. The false publication rate uses automatically published documents as the denominator, and treats any wrong or unexpected publication as a failure. Empty denominators appear as null. Timing covers reading through the domain decision, excluding the database, queue and web server.

## Comparing live runs

Keep the corpus fixed, save both reports and record the prompt, tool version and model. Run `node evals/report.mjs artifacts/evals/live.json` after the opt-in test. Inspect false publications individually before comparing throughput. For monetary estimates, separate input, cached input and output using the provider's rate card for the exact model and date. The fixture totals cannot predict a production invoice.
