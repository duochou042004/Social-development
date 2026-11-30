---
name: handover
description: Hand this session over to the next one for the Social-development repository. Use when context use reaches the 300K soft limit, when the owner asks to end or hand over the session, or before stopping with unfinished work. Updates progress.json and HANDOFF.md, writes a goal-mode prompt under 4,000 characters to docs/modernization/handoff/NEXT_SESSION_GOAL.md, and validates it with a script.
---

# Session handover

Implements `docs/modernization/HANDOFF.md` section 1. The repository is the only record between
sessions; never rely on chat history or memory. In the harness model
(`docs/harness/README.md`) this session is the executing harness and the next session verifies
the handover record before starting new work.

## When

| Context used (1M window) | Action |
| --- | --- |
| < 300K | Normal work. Update `progress.json` after each task loop. |
| 300K soft limit | Start no new task. Finish or park the current step, then run this skill. |
| 400K hard limit | Handover must already be complete. Do no further work. |

Measure context with the session usage tool when available (`get_usage`, field
`context.tokensUsed`); otherwise estimate from tool output volume and hand over early when
unsure. Also run this skill when the owner asks to stop.

## Steps

1. **Freeze the working tree.** Run `git status --porcelain`, `git branch --show-current`,
   `git log --oneline -5`. Do not reset, clean, stash or discard anything. Commit only if the
   owner allowed commits in this session; otherwise every changed or untracked path must be listed
   in `progress.json` `branch.uncommitted` (directories may be listed once with a trailing `/`).
   Stop any background processes and containers this session started; list any you keep.
2. **Update `progress.json`** (valid JSON, absolute dates): `updated`, `phase`, `currentTask`
   (status and where it stopped), task/backlog statuses, `evidence` (each command with result;
   "not-run" with reason; independent QA verdicts), `blockers`, `decisions`, `risks`,
   `nextTask`, `handoff` (two or three sentences), and append to `handoffHistory`
   (`date`, `from`, `prompt`).
3. **Update `docs/modernization/HANDOFF.md`**: section 2 (current state, verified environment)
   and section 3 (backlog) must match reality; mark finished items with their evidence location.
4. **Write the goal prompt** to `docs/modernization/handoff/NEXT_SESSION_GOAL.md` from
   `template.md` in this folder. Rules: under 4,000 characters; self-contained; point at files
   instead of restating them; keep the sections START, GOAL, GUARDRAILS, HANDOVER, DONE WHEN;
   name open owner decisions explicitly; no emoji; no secret values.
5. **Validate** from the repository root:

   ```bash
   python3 -I .claude/skills/handover/scripts/check_handover.py
   ```

   ```bash
   wc -c docs/modernization/handoff/NEXT_SESSION_GOAL.md
   ```

   The script checks `progress.json` keys, that the prompt is not empty and is under 4000 in
   both characters and bytes, that every repository path in the prompt exists, the required
   sections, and that every `git status` entry is listed in `branch.uncommitted` (renames,
   spaces and non-ASCII paths handled; sandbox-masked hidden files ignored, so a change to a
   masked file such as `.env.example` is not visible from inside the sandbox; text after ` (` in
   an entry is a comment), that `branch.committed: true` comes with a clean tree, and that
   `branch.working` is the current branch. Fix every FAIL and re-run until it exits 0. Treat WARN
   as something to fix unless there is a stated reason.
6. **Report to the owner**: the prompt path, its length, the checker output, what is uncommitted,
   and the decisions waiting for them. The next session starts from that prompt in this same
   checkout (uncommitted work does not exist in a fresh worktree).

## Dry run

To test without replacing the real prompt, write to a scratch path and pass it:

```bash
python3 -I .claude/skills/handover/scripts/check_handover.py --prompt <path-relative-to-repo>
```

The prompt path must be inside the repository for the relative check; use a file under
`docs/modernization/handoff/` named `DRY_RUN_GOAL.md` and delete it after the run.
