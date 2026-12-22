# ADR-0003: Acknowledged, idempotent message sends

- Status: Accepted (2026-11-30, approved by the repository owner at Gate G0 in session 3)

## Context

Hub methods return no result and swallow failures (`MessageError` event); the client only
queues when `navigator.onLine` is false; `TempId` is not unique; retries can duplicate or lose
messages (F-07, R-03).

## Decision

1. Every client-originated send carries a `clientMessageId` (UUID). The existing `TempId` field
   is reused on the wire for compatibility and stored as the idempotency key.
2. MongoDB gets a unique partial index on `(SenderId, TempId)` where `TempId` exists. A retry
   with the same key returns the stored message instead of inserting.
3. Hub send methods return a typed result `SendAck { clientMessageId, messageId, status,
   createdAt, error? }` only after the insert succeeds. Failures return `status=failed` with a
   stable error code; they are not hidden behind a normal completion.
4. The client queues on any invoke failure or non-connected state (not `navigator.onLine`),
   persists the user ID with each queued item, removes the item only on a matching ack, and
   shows pending / retrying / failed / sent states with manual retry.
5. Reconnect uses `withAutomaticReconnect` with bounded exponential backoff and jitter, then a
   visible terminal state with manual reconnect.
6. Existing events (`MessageSent`, `ReceiveMessage`) remain for one release for older clients.

## Consequences

- Index creation must run in the release job against existing data; existing documents with
  duplicate `(SenderId, TempId)` must be detected first (dry-run query in the runbook).
- Side effects after insert (unread, push) become idempotent consumers (outbox, roadmap Phase 3).
- Fault-injection tests are required before acceptance.

## Implementation notes (T3.5, 2026-12-22)

- Messages without a key are stored with `tempId: null`, so "where `TempId` exists" would match
  them all and allow one such message per sender. The partial filter must be
  `{ tempId: { $type: "string" } }`; the server stores a blank key as null.
- The index is created at API startup, not in a release job (owner decision D-35). Existing
  duplicates are logged and do not stop the API; the index is then missing until they are removed
  and the API restarts. The lookup must repeat the `$type` condition to use the partial index.
