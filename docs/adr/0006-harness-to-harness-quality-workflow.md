# ADR-0006: Harness-to-harness (HoH) quality workflow for agent work

- Status: Accepted (2026-11-30, approved by the repository owner in session 2)
- Deciders: repository owner

## Context

Most changes in this repository will be made by AI coding agents across many sessions with no
shared memory. Session 1 showed both the value and the gaps of independent review: a separate
reviewer found one wrong key fact and seven partially correct findings, but the process was ad
hoc. The owner asked for a structured workflow (harness, agents, hooks, skills) that prevents
low-quality output, with a harness-to-harness pattern, and gave guidance that reminders belong in
`CLAUDE.md` and hooks only where a real block is needed. The remote repositories have no branch
protection (F-30), so local controls are the only guard against an agent pushing to `develop`.

## Decision

1. Every unit of agent work is a harness with a fixed contract: inputs (goal prompt, task spec
   with acceptance criteria, `progress.json`, allowed scope, guardrails) and required outputs
   (diff or uncommitted file list, evidence, self-check, handoff record).
2. A task is accepted only by a verifying harness that did not write the change, re-runs checks
   itself, is read-only, and records a verdict in `progress.json`. At most two reject loops, then
   the owner decides.
3. Session handover uses the same contract; the incoming session verifies the handover record
   before new work.
4. Mechanisms: `CLAUDE.md`/`AGENTS.md` for rules and reminders; project skills for repeatable
   procedures (handover, verify, qa-review, later dependency-patch); one read-only `verifier`
   subagent; `permissions.deny`/`ask` plus one `PreToolUse` Bash hook for hard blocks only
   (protected-branch pushes, history rewrites, data and volume deletion). No `SessionStart` hook,
   no user-level hooks, no plugin.

Details: [docs/harness/README.md](../harness/README.md).

## Consequences

- Each task costs one extra verification pass; documentation tasks may be accepted with listed
  factual corrections, code changes need a second pass after corrections.
- The hook must be tested against a table of allowed and blocked commands before it is enabled
  (implemented in Python as `.claude/hooks/guard_bash.py`; invalid input blocks).
- The owner remains the only party that passes roadmap gates and approves permission or sandbox
  widening.
- Revisit after T1.1 and T1.2: remove any piece that found no defects and added friction.

## Alternatives considered

- Reminders only (`CLAUDE.md`, no hook): rejected for destructive git and volume commands,
  because a reminder can be forgotten and the remote is unprotected.
- Port the EngLMS `agent-policy.sh` with session limits: rejected; it is tied to another
  project's agents and task IDs, and this project does not run many parallel subagents.
- A general multi-agent orchestration framework: rejected as speculative.
