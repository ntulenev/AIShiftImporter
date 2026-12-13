# Before handling real schedules

The demo assumes one directory, a trusted local operator, local wall-clock times and fictional personnel. Decide who owns each of the following controls before a pilot.

* **Access.** Authenticate uploads and administrative actions. Authorize every file download, review and billing query. Scope idempotency keys and data by tenant. Configure TLS, request throttling, upload scanning and private dashboard access.
* **Data lifecycle.** Treat files, source quotes, shift rows, employee matches, telemetry and backups as sensitive. Select a retention policy for each. Check the provider's handling of data, regions and logs before enabling model access.
* **Quality.** Test each partner layout on a held-out corpus. Include ambiguous dates, multiple shifts per employee, missing legends, malicious text and daylight-saving transitions. The demo uses local wall time and treats an earlier end as next day. A production schedule needs a location and time-zone policy.
* **Cost.** Set provider-side spending limits, monitor unknown usage and compare ledger totals with invoices. Request byte estimates can reject large inputs, especially images. A model can exceed an estimate on a single call. Bound concurrency across replicas.
* **Recovery.** Run migrations with an appropriate database role. Rehearse restore, interrupted publication, lease expiry and provider failure. A reservation followed by a crash may require a coordinator to finish an import. Monitor oldest queued work, review age and failed publication attempts.
* **Release.** Pin the model and version the instructions and tools together. Compare live and replay evaluations before rollout. Keep a way to disable the agent while CSV and manual review remain available.
