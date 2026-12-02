# D-21 staging: files the owner copies into `.claude/`

> Session 6, 2026-12-02. Temporary folder. D-21 (`docs/harness/HANDOVER_TRIGGER_PROPOSAL.md`)
> changes files under `.claude/`, which are read-only inside the Claude Code sandbox (a Bash
> write to `.claude/hooks` failed with "Read-only file system"). The agent did not work around
> that. It staged the exact target files here (merged into `develop` in staged form); the owner
> copies them outside the sandbox, and the agent then commits the copies and deletes this folder
> in a follow-up pull request.

## Files

| Staged file | Target | Change |
| --- | --- | --- |
| `hooks/handover_stop_check.py` | `.claude/hooks/handover_stop_check.py` | New: the Stop hook (proposal section 3) |
| `hooks/test_handover_stop_check.py` | `.claude/hooks/test_handover_stop_check.py` | New: 21 cases (proposal section 4, plus the OPEN OWNER ITEMS boundary) |
| `skills/handover/SKILL.md` | `.claude/skills/handover/SKILL.md` | Trigger table, enforcement note, merge-record rule (proposal section 2) |
| `skills/merge-pr/SKILL.md` | `.claude/skills/merge-pr/SKILL.md` | Gate 5: ruleset 28564515 is active; section 4: `get_usage` and prompt refresh with each merge record |
| `settings.json` | `.claude/settings.json` | Adds the `Stop` hook entry next to `PreToolUse` (proposal section 3); nothing else changes |

Differences from the proposal draft: the GOAL section also ends at `OPEN OWNER ITEMS` (the
session 5 prompt used that header, so owner items would have counted as GOAL text), and the ID
match also rejects `T1.3` inside `T1.3.1` or `D-21` inside `D-21-IMPLEMENT`.

## Owner steps (outside the sandbox, from the repository root)

Review first:

```bash
git diff --no-index .claude/settings.json docs/harness/d21-staging/settings.json
```

```bash
git diff --no-index .claude/skills/handover/SKILL.md docs/harness/d21-staging/skills/handover/SKILL.md
```

```bash
git diff --no-index .claude/skills/merge-pr/SKILL.md docs/harness/d21-staging/skills/merge-pr/SKILL.md
```

Copy (works on any branch that contains this folder, for example `develop` after the merge):

```bash
cp docs/harness/d21-staging/hooks/handover_stop_check.py docs/harness/d21-staging/hooks/test_handover_stop_check.py .claude/hooks/ && cp docs/harness/d21-staging/skills/handover/SKILL.md .claude/skills/handover/SKILL.md && cp docs/harness/d21-staging/skills/merge-pr/SKILL.md .claude/skills/merge-pr/SKILL.md && cp docs/harness/d21-staging/settings.json .claude/settings.json
```

Then tell the agent "copied". On a new `chore/` branch the agent runs
`python3 -I .claude/hooks/test_handover_stop_check.py`, checks `git diff` against this table,
commits the five targets, removes this folder and opens the follow-up pull request.

Until then the hook is not active and the skills still carry the old text; the enforcement
lives in this folder and in `docs/modernization/HANDOFF.md` section 1.

The hook takes effect in a session started after the copy (Claude Code reads hooks at session
start). Rollout step 4 of the proposal (live check: a stale prompt blocks one stop) runs then.

Rollback: remove the `Stop` entry from `.claude/settings.json`.
