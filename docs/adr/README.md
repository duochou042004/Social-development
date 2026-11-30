# Architecture Decision Records

Short records of decisions that are expensive to reverse. Format: context, decision,
consequences, status. Status values: Proposed, Accepted, Superseded, Rejected.

| ADR | Title | Status |
| --- | --- | --- |
| [0001](0001-incremental-modernization-not-rewrite.md) | Incremental modernization of the existing system; no rewrite | Proposed |
| [0002](0002-target-dotnet-10-lts.md) | Target .NET 10 LTS for the API, tests and images | Proposed |
| [0003](0003-message-send-acknowledgement-and-idempotency.md) | Acknowledged, idempotent message sends | Proposed |
| [0004](0004-realtime-connection-routing-and-presence.md) | Realtime routing by user/group; distributed presence | Proposed |
| [0005](0005-quality-and-security-gates.md) | CI quality and dependency-security gates | Proposed |
| [0006](0006-harness-to-harness-quality-workflow.md) | Harness-to-harness (HoH) quality workflow for agent work | Accepted |

Rules: one decision per record; never edit an Accepted record's decision, write a new record
that supersedes it; link the record from the PR that implements it.
