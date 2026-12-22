---
name: handover
description: Hand this session over to the next one for the Social-development repository. Use when context use reaches 250K (finish the task loop first) or the 300K soft limit, when the owner asks to end or hand over the session or declines or pauses the next task, when the Stop hook reports a stale handover record, or before stopping with unfinished work. Updates progress.json and HANDOFF.md, writes the next-session prompt under 4,000 characters to docs/modernization/handoff/NEXT_SESSION_GOAL.md, and validates it with a script.
---

# Session handover

This file is the only place for the context thresholds and the handover checklist (D-37); other
documents keep one line and a pointer here. The repository is the only record between sessions; never rely on chat history or memory. In the harness model
(`docs/harness/README.md`) this session is the executing harness and the next session verifies
the handover record before starting new work.

## When

| Situation (1M context window) | Action |
| --- | --- |
| < 250K and work continues | Normal work; read and record context use at the points below. |
| 250K to 300K | Finish the current task loop, then hand over; start no new task loop. |
| 300K soft limit | Start no new task. Finish or park the current step, then run this skill. |
| 400K hard limit | Handover must already be complete. Do no further work. |
| Owner declines or pauses the next task ("not now", "stop", "later"), or the session ends with no task in progress | Run this skill in the same turn, before the final reply. |

**Readings (D-38).** Read context use at session start, before each task loop, before QA, after each
merge and at handover, and in between when a loop runs long. Use the session usage tool when
available (`get_usage`, field `context.tokensUsed`); otherwise estimate from tool output volume and
hand over early when unsure. Record the latest reading in `progress.json` `context` (`tokensUsed`,
`date`, `session` as "session <N>"), and the one after a merge also in the merge evidence.

**Budget check before a loop (D-38).** Start a task loop only if `tokensUsed` plus the expected cost
of the loop stays at or below 300K. The first expected value is 110K; correct it from recorded
readings. Otherwise split the task or hand over.

Also run this skill when the owner asks to stop.

Enforcement (D-21): the `Stop` hook `.claude/hooks/handover_stop_check.py` blocks ending a turn
once, with the reason, when the GOAL section of `NEXT_SESSION_GOAL.md` does not name
`progress.json` `nextTask.id` as a whole word, or when `branch.working` is neither the current
branch nor an existing local branch. Keep `nextTask.id` a single task ID exactly as the prompt
writes it (for example `T1.4`, not `D-21 then T1.4`). The hook cannot read the context counter;
the thresholds above stay your responsibility.

## Steps

Between handovers: every merge record (the commit that records a merge-pr result, for example
`chore/record-pr-<n>-merge`) also rewrites the START, GOAL and DONE WHEN sections of
`NEXT_SESSION_GOAL.md` for the new `nextTask` (START names the branch, the base SHA and the merged
pull request) and sets `branch.working` to the branch the work
continues on. The prompt then never lags behind `progress.json`, and a full handover only adds
the session summary.

1. **Freeze the working tree.** Run `git status --porcelain`, `git branch --show-current`,
   `git log --oneline -5`. Do not reset, clean, stash or discard anything. Commit and push
   your own work on the topic branch (D-19); every path left uncommitted must be listed in `progress.json` `branch.uncommitted` (directories may be listed once with a trailing `/`).
   Work that was not verified is recorded as such: in `currentTask.status` and as `not-run`
   evidence with the reason, never as done.
   Stop any background processes and containers this session started; list any you keep.
2. **Update `progress.json`** (valid JSON, absolute dates): `updated`, `phase`, `currentTask`
   (status and where it stopped), task/backlog statuses, `evidence` (each command with result;
   "not-run" with reason; independent QA verdicts), `blockers`, `decisions`, `risks`,
   `nextTask`, `handoff` (two or three sentences), `context` (see Readings), and append to
   `handoffHistory` (`date`, `from` as "session <N>", `prompt`). If an earlier session ended without
   a handover, the next session first appends its missing entry with `from` as
   "session <N> (no handover)"; otherwise the checker reports a session mismatch.
   `currentTask.phase` is `not-started`, `in-progress` (from the first change until the merge) or
   `done`; `status` stays free text. A task in progress needs `plan`, `acceptanceCriteria` and
   `nextStep` (one concrete action and its file).
3. **Update `docs/modernization/HANDOFF.md`**: append this session's entry to section 2; correct or
   remove notes in section 3 that no longer hold.
   **Archive**, moving values unchanged, so that only the last two sessions stay live: older
   `evidence.session<N>` to `docs/history/evidence/session-<N>.json`; closed tasks, backlog items,
   risks and blockers and older `completed` entries to the same list in
   `docs/history/progress-archive.json`; older section 2 entries to the end of
   `docs/history/SESSION_LOG.md`. Update pointers to what moved. Commit a status
   change (for example a backlog item set to done) before you archive that entry; both in one step show
   as LOST. Then compare with the commit before the move; it must print no LOST line:

   ```bash
   python3 -I scripts/check_records_archive.py <commit>
   ```

4. **Write the goal prompt** to `docs/modernization/handoff/NEXT_SESSION_GOAL.md` from
   `template.md` in this folder. Rules: under 4,000 characters; self-contained; point at files
   instead of restating them; keep the sections START, GOAL, GUARDRAILS, HANDOVER, DONE WHEN;
   name open owner decisions explicitly; no emoji; no secret values.
   The owner pastes the prompt as a normal message, never as a whole into `/goal`: `/goal` judges
   every line as a finish condition, so a reading step can keep a finished session from ending.
   Only the text under DONE WHEN may go to `/goal`. Write there only results that a command or a
   pull request can show, no instructions, and always allow a clean handover as an alternative.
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
   `branch.working` is the current branch. It also checks that `branch.baseCommit` is an existing
   ancestor of HEAD, that GOAL names `nextTask.id`, the `currentTask.phase` rule of step 2, and
   that `context.tokensUsed` exists and has the session number of the last `handoffHistory` entry.
   A reading exactly one session newer is a WARN: normal while a session works, but at handover it
   means the `handoffHistory` entry is missing. Above 300K is a WARN too. The script cannot prove
   test results. Fix every FAIL and re-run until it exits 0. Treat WARN as something to fix unless
   there is a stated reason. Tests: `test_check_handover.py` beside the script.
6. **Report to the owner**: the prompt path, its length, the checker output, what is uncommitted,
   and the decisions waiting for them. The next session starts from that prompt in this same
   checkout (uncommitted work does not exist in a fresh worktree), or on a new device in a fresh
   clone after `docs/runbooks/NEW_DEVICE_SETUP.md`.

## Dry run

To test without replacing the real prompt, write to a scratch path and pass it:

```bash
python3 -I .claude/skills/handover/scripts/check_handover.py --prompt <path-relative-to-repo>
```

The prompt path must be inside the repository for the relative check; use a file under
`docs/modernization/handoff/` named `DRY_RUN_GOAL.md` and delete it after the run.
