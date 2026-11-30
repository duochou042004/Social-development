# ADR-0004: Realtime routing by user/group; distributed presence

- Status: Accepted (2026-11-30, approved by the repository owner at Gate G0 in session 3)

## Context

`ConnectionRegistry` stores one connection per user in process memory; direct sends, typing,
receipts and push suppression depend on it (F-08). Removed/banned users stay in SignalR groups
(F-05). Redis is already the SignalR backplane.

## Decision

1. Route user-targeted events with `Clients.User(userId)` using an explicit `IUserIdProvider`
   that reads the `NameIdentifier` claim. The backplane then reaches every connection of the
   user on every node.
2. Keep `conversation:{id}` SignalR groups for fan-out. On any membership loss (remove, ban,
   leave, unsubscribe, group delete) the server removes all of the user's connections from the
   group. Connection IDs per user are tracked in Redis (`set` per user with TTL refreshed by
   heartbeat) so removal works across nodes; in single-node mode an in-memory multi-map is used.
3. Presence ("online", push suppression) is derived from the Redis connection set, not from a
   local dictionary. Disconnect removes only the disconnecting connection ID.
4. Push suppression policy is separate from routing: a user is "online" for suppression only if
   at least one connection was active within the heartbeat window.

## Consequences

- Multi-tab, multi-device and multi-node behavior becomes testable and consistent.
- Requires a Redis dependency for multi-node; single-node keeps working without Redis.
- Tests: two connections same user, connection ordering on disconnect, removal while connected,
  two-node simulation with a shared Redis (container) in CI.
