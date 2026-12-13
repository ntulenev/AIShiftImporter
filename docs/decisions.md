# Architecture decision records

## ADR 001 · Use PostgreSQL as the inbox

**Accepted.** An upload must survive process restarts and return a polling ID before parsing. The file and queue state share one insert. A unique request key makes retries atomic. Workers skip locked rows, and a lease permits recovery. Polling adds latency and requires monitoring queue depth.

## ADR 002 · Give the model read-only tools

**Accepted.** Each model turn requests one typed operation. The host supplies only the uploaded content, a bounded sheet reader and exact personnel lookups. The model submits draft rows. The application owns the transaction and the decision. A new partner layout can require an additional evidence verifier before automatic publication is safe.

## ADR 003 · Prefer a review after an interrupted inference

**Accepted.** Losing a network response leaves the provider charge uncertain. A durable marker prevents starting the session twice. The narrow window between reserving a session and sending the first request can send a file to review even if the provider received nothing. A confirmed HTTP 429 permits one bounded retry inside that session.

## ADR 004 · Account for tokens independently

**Accepted.** Each completed response is recorded before its requested tool runs. The ledger survives rejection and validation failures. Unreported counts stay unknown. Finance must reconcile provider invoices separately when a response was lost.
