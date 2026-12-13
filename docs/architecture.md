# How an import reaches the calendar

A partner posts one attachment. The upload handler validates the envelope, then PostgreSQL assigns the durable identity. The caller can disconnect as soon as the receipt arrives. A hosted worker claims one row at a time, creates an isolated service scope and passes a leased job to the application layer.

```mermaid
flowchart TD
    Post[POST /api/imports] --> Q[(PostgreSQL queue)]
    Q --> W[Worker lease]
    W --> R{Standard CSV?}
    R -->|Yes| CSV[Typed CSV reader]
    R -->|No| AI[Agent and read-only tools]
    CSV --> V[Validate whole roster]
    AI --> V
    V -->|Complete| P[Commit all shifts]
    V -->|Uncertain| M[Review queue]
    M -->|Correct| V
    M -->|Reject| X[Close import]
```

| Boundary | Ownership | Example |
| --- | --- | --- |
| HTTP and Transport | Multipart validation, polling contract and manual commands | [Upload](../src/AIShiftImporter/Routing/Imports/UploadEndpoint.cs) |
| Logic and Models | Reader selection, invariants and allowed transitions | [Decision](../src/Models/Imports/ImportTransition.cs) |
| Documents | File signatures, decoding and bounded worksheet access | [Workbook](../src/Documents/Excel/WorkbookFormat.cs) |
| Agent | Session lifetime, step accounting and typed tool dispatch | [Loop](../src/Agent/RosterAgent.cs) |
| OpenAI | Provider request, response decoding, quota estimates and replay | [Session](../src/OpenAI/ResponsesSession.cs) |
| Persistence | Claims, employee locks, publication and billing | [Publisher](../src/Persistence/Imports/ImportPublisher.cs) |

## Failure boundaries

The request key identifies one submission. The lease number fences stale workers. Before the model session, a conditional update marks the import as started. A worker that loses the lease after that point can leave an incomplete draft, so a replacement sends the document for review. Each provider response has its own ledger key consisting of import ID, attempt and turn.

Publication locks the import and employees, checks the entire proposal and writes shifts with the decision in one transaction. A competing reviewer receives a conflict if another decision already won. Readers see the committed calendar. Usage is stored separately so a rollback leaves the cost visible.

See the [decision record](decisions.md) for the trade-offs.
