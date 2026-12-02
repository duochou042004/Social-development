# Proposal: enforce the session handover (owner decision needed)

> Status: accepted by the owner 2026-12-02 (D-21); implemented in session 6 (2026-12-02): staged
> (PR 58), then copied into `.claude/` by the owner and committed with the session 6 handover
> (PR 70). Differences from the draft: the GOAL section also ends at OPEN OWNER ITEMS, and the ID
> match also rejects `T1.3` inside `T1.3.1` or `D-21` inside `D-21-IMPLEMENT`.
> Originally proposed 2026-12-01 (session 4). The owner applies it: agents cannot edit
> `.claude/skills/`, `.claude/hooks/` or `.claude/settings.json` (sandbox write protection and the
> AGENTS.md rule that agents never change their own guards).

## 1. Problem

The handover is instruction-only. `AGENTS.md`, `docs/modernization/HANDOFF.md` section 1 and
`.claude/skills/handover/SKILL.md` tell the agent to hand over at 300K context or when the owner
asks to stop. Nothing checks this while the session is running. `check_handover.py` runs only
when an agent decides to run it, and it does not compare the goal prompt with `progress.json`
`nextTask`.

Incident (session 4, 2026-12-01). After T1.2 was merged, the owner answered "Not now" to starting
T1.3. The agent ended the session and said the records were enough. `progress.json` named T1.3,
but `NEXT_SESSION_GOAL.md` still asked the next session to do T1.1, which was already merged.
`branch.working` also named a deleted branch. The agent had never measured context: it was at
299K when the owner asked. The owner had to request the handover.

## 2. Change 1: widen the skill trigger (`.claude/skills/handover/SKILL.md`, "When")

Replace the table with:

| Situation | Action |
| --- | --- |
| < 250K and work continues | Normal work. After each merge-pr, call `get_usage` and record `context.tokensUsed` in the merge evidence. |
| 250K to 300K | Finish the current task loop, then hand over; start no new task loop. |
| 300K soft limit | Start no new task. Finish or park the current step, then run this skill. |
| 400K hard limit | Handover must already be complete. Do no further work. |
| Owner declines or pauses the next task ("not now", "stop", "later"), or the session ends with no task in progress | Run this skill in the same turn, before the final reply. |

Add one rule under "Steps": every merge record (the `chore/record-pr-<n>-merge` commit) also
rewrites the GOAL and DONE WHEN sections of `NEXT_SESSION_GOAL.md` for the new `nextTask`. The
prompt then never lags behind `progress.json`, and a full handover only adds the session summary.

## 3. Change 2: Stop hook that blocks a stale handover

A new script, `.claude/hooks/handover_stop_check.py`, registered as a `Stop` hook. It runs every
time the agent tries to end a turn and blocks once, with a reason, when the handover record is
stale. It checks only the two facts that failed in the incident, so it does not fire during
normal task work:

1. The GOAL section of `NEXT_SESSION_GOAL.md` does not name `progress.json` `nextTask.id`.
2. `progress.json` `branch.working` is not the current branch, and that branch no longer exists
   locally (it was merged and deleted).

Exit code 2 blocks the stop and shows the reason to the agent (Claude Code hook behaviour; not
documented in this repository, to be confirmed in rollout step 4). If the input has
`stop_hook_active: true` (the agent was already blocked once in this stop sequence), the script
exits 0, so the agent can never be trapped in a loop. Missing or unreadable files exit 0 with a
warning: the hook must not block work in another checkout or before `progress.json` exists.

Draft script (for the owner to review and copy; tests below):

```python
#!/usr/bin/env python3
"""Stop hook: block ending a turn while the session handover record is stale."""
import json
import os
import re
import subprocess
import sys

PROMPT = "docs/modernization/handoff/NEXT_SESSION_GOAL.md"


def goal_section(text):
    match = re.search(
        r"^GOAL\n(.*?)(?=^(?:OPEN OWNER DECISIONS|GUARDRAILS|HANDOVER|DONE WHEN)\b|\Z)",
        text,
        re.M | re.S,
    )
    return match.group(1) if match else ""


def main():
    try:
        event = json.load(sys.stdin)
    except ValueError:
        event = {}
    if event.get("stop_hook_active"):
        return 0
    repo = os.environ.get("CLAUDE_PROJECT_DIR") or event.get("cwd") or "."
    try:
        progress = json.load(open(os.path.join(repo, "progress.json"), encoding="utf-8"))
        prompt = open(os.path.join(repo, PROMPT), encoding="utf-8").read()
    except (OSError, ValueError) as error:
        print(f"handover_stop_check: skipped ({error})", file=sys.stderr)
        return 0
    next_task = progress.get("nextTask") if isinstance(progress, dict) else None
    branch = progress.get("branch") if isinstance(progress, dict) else None
    if not isinstance(next_task, dict) or not isinstance(branch, dict):
        print("handover_stop_check: skipped (progress.json has an unexpected shape)", file=sys.stderr)
        return 0
    reasons = []
    next_id = str(next_task.get("id", ""))
    if next_id and not re.search(rf"\b{re.escape(next_id)}\b", goal_section(prompt)):
        reasons.append(f"{PROMPT} GOAL does not name nextTask {next_id}")
    working = str(branch.get("working", ""))
    head = subprocess.run(["git", "-C", repo, "branch", "--show-current"],
                          capture_output=True, text=True)
    current = head.stdout.strip()
    exists = subprocess.run(["git", "-C", repo, "rev-parse", "--verify", "--quiet",
                             f"refs/heads/{working}"], capture_output=True).returncode == 0
    if head.returncode == 0 and working and working != current and not exists:
        reasons.append(f"progress.json branch.working={working} no longer exists (current: {current})")
    if reasons:
        print("Handover record is stale: " + "; ".join(reasons)
              + ". Run the handover skill (.claude/skills/handover/SKILL.md) before stopping.",
              file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main())
```

Registration in `.claude/settings.json`, next to the existing `PreToolUse` entry:

```json
"Stop": [
  {
    "hooks": [
      {
        "type": "command",
        "command": "python3 -I \"$CLAUDE_PROJECT_DIR/.claude/hooks/handover_stop_check.py\""
      }
    ]
  }
]
```

Unlike the guard hook, this one has no `|| exit 2`. If Python is missing, the stop goes ahead:
a broken handover check must not stop a session from ending.

## 4. Tests to add before registering (`.claude/hooks/test_handover_stop_check.py`)

Each case builds a throwaway git repository under `$TMPDIR` and feeds the hook JSON on stdin:

| Case | Expected |
| --- | --- |
| Prompt GOAL names nextTask, branch.working is the current branch | exit 0 |
| Prompt GOAL names an older task than nextTask (the session 4 incident) | exit 2, reason names both |
| nextTask ID appears only outside GOAL (for example in DONE WHEN) | exit 2 |
| branch.working deleted, current branch develop | exit 2 |
| branch.working exists but is not checked out (work parked on another branch) | exit 0 |
| `stop_hook_active: true` with a stale record | exit 0 |
| `progress.json` or the prompt missing, or invalid JSON | exit 0 with a warning |
| T1.3 versus T1.30: ID matched as a whole word | correct result either way |
| `progress.json` is a list, or `nextTask`/`branch` is not an object | exit 0 with a warning |
| Directory is not a git repository (git fails) | branch check skipped; prompt check still applies |

Smoke test of the draft (2026-12-01, throwaway repository under `$TMPDIR`): incident case exit 2
with both reasons; `stop_hook_active` exit 0; fresh record exit 0; nextTask T1.30 against a T1.3
prompt exit 2; missing `progress.json` exit 0 with a warning. Against the real session 5 prompt,
the GOAL section ends at OPEN OWNER DECISIONS. A first draft that matched headers by pattern ran
into the next section; it was fixed to match the known section names. This is not the test file
above, which remains to be written.

## 5. Limits

- The hook cannot read the context counter, so the 250K/300K triggers stay instruction-based
  (`get_usage`). Change 1 makes the agent record the number after each merge, so a missed check
  shows up in the evidence.
- It checks that the prompt names the right task, not that it is otherwise correct. The
  independent QA of the handover still does that.
- With `stop_hook_active` the agent can stop after one block without fixing anything. The block
  message is then in the transcript, and the next session's handover verification
  (`docs/harness/README.md` section 4) catches the stale record.

## 6. Rollout

1. Owner reviews this proposal and decides (record as a new D-entry in
   `docs/modernization/RISK_DECISION_LOG.md`).
2. Owner, or an agent given the explicit go-ahead, adds the script and its tests outside the
   sandbox write protection; tests pass.
3. Owner applies the `SKILL.md` table and the `settings.json` registration.
4. Live check: on a throwaway branch with a stale prompt, the next stop is blocked once with the
   reason, and stops normally after the handover is refreshed.

Rollback: remove the `Stop` entry from `.claude/settings.json`.
