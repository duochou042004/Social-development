# Audit: context management and safe handoff

> Date: 2026-12-22 (session 20, after the PR 112 handover). Status: **phases 1 to 3 approved by the
> owner (D-37)**; progress is in `progress.json` `currentTask`, corrections in section 10; phase 4 is decided after phases 1 to 3 are measured. The audit itself
> changed no implementation, hook, skill, setting or policy.
> Claude Code 2.1.354, Claude desktop app, 1M context window.

Evidence labels: **[M]** measured in this audit; **[E]** estimate; **[D]** official documentation,
page text read; **[D-]** official documentation, but only a summary of a truncated page was read, so
confirm before relying on it.

## 1. Executive summary

**Works.** The records are durable: seven sessions in a row continued from the repository alone. The
usage figure is trustworthy. Writing the handoff is cheap (2K to 20K tokens). QA is independent and
runs outside the main context.

**Does not work.**

1. **The policy is measured too late.** Usage is read only after a merge. In 3 of 6 earlier sessions
   the first reading was already above the 300K soft limit. Nothing enforces or even notices the
   thresholds.
2. **Receiving a handoff is the expensive part.** Startup costs 86K to 89K tokens, and orientation
   costs another 63K to 142K before the first edit. With one task loop on top, 250K is usually passed
   before the merge.
3. **The validators check form, not truth.** Four of seven simulated broken states passed both
   validators, including false evidence and an empty plan.
4. **The records grow without limit.** `progress.json` grew from 39 KB to 225 KB in 22 days; about two
   thirds is evidence of closed sessions.
5. **The goal prompt mixes procedure with the finish condition.** In session 20 this blocked the
   session from ending ten times after the work was done.

**Main recommendation.** Keep 250K/300K/400K. Measure at phase boundaries with a small hook, check the
budget before a task loop starts, archive closed evidence, and make the validators compare records with
git. Project instructions are only about 3% of startup, so shortening `AGENTS.md` would not help.

## 2. Existing architecture

| Part | Kind | Role |
| --- | --- | --- |
| `CLAUDE.md` -> `AGENTS.md` | Native loading | Always loaded; rules, task loop, thresholds |
| `docs/modernization/handoff/NEXT_SESSION_GOAL.md` | Custom, pasted into native `/goal` | Starts the next session |
| `progress.json` | Custom | State, evidence, backlog, decisions, history |
| `docs/modernization/HANDOFF.md` | Custom | Thresholds, session log, old backlog |
| `handover`, `merge-pr`, `verify`, `qa-review` skills | Native mechanism, custom text | Procedures, loaded on use |
| `verifier` agent | Native mechanism, custom text | Independent QA in its own context |
| `.claude/hooks/handover_stop_check.py` | Native `Stop` event, custom script | Blocks once if the prompt does not name `nextTask.id` or the branch is gone |
| `.claude/hooks/guard_bash.py` | Native `PreToolUse` event, custom script | Git and data safety; unrelated to context |
| `check_handover.py`, `verdict_only.py` | Custom scripts | Run only when an agent decides to |
| `get_usage` | MCP tool of the desktop app (`ccd_session_mgmt`) | Only usage source; not a Claude Code command |
| Plan, task list, session tools | Desktop app MCP servers | Not part of the repository |

There is no `.claude/rules/`, no user `CLAUDE.md`, no status line, no auto-memory file and no compaction
setting in this project [M].

```mermaid
sequenceDiagram
    participant O as Outgoing session
    participant R as Repository
    participant N as Next session
    O->>O: work, no usage check
    O->>R: merge PR
    O->>O: get_usage (first reading)
    alt below 250K
        O->>O: next task loop
    else 250K or more
        O->>R: progress.json, HANDOFF.md, goal prompt
        O->>O: check_handover.py (if remembered)
    end
    Note over O: Stop hook checks task ID and branch only
    N->>N: startup 86K-89K
    N->>R: read records, re-run one check, read code (63K-142K)
    N->>N: first edit
```

## 3. Context consumption

Source: the transcripts of sessions 14 to 20 (main conversation only) and `get_usage`. The totals are
the prompt sizes the API reported.

### 3.1 Startup

First request of session 20: **88,635 tokens** [M]. The seven sessions range from 85,774 to 88,804 [M].

| Contributor | Tokens | Basis | When loaded | Can the project change it? |
| --- | --- | --- | --- | --- |
| MCP tools loaded in full | 20,215 | M | Every start | Partly. These are mostly the app's own servers (browser, artifacts, sessions, docs, widgets), not the user's connectors |
| Built-in tools | 16,336 | M | Every start | No |
| System prompt | 10,937 | M | Every start | No |
| Skill list | 9,953 | M | Every start | Yes. It sits at the default cap of 1% of the window [D-], so it is long because the window is 1M |
| MCP server instructions | 3,600 | M | Every start | Yes, by turning connectors off |
| Everything else in the first request | 27,594 | M (total) | Every start | See below |

The last row, split by character count (65,600 characters, so the split is an estimate):

| Part | Characters [M] | Tokens [E] |
| --- | --- | --- |
| Names of 365 deferred tools | 19,600 | 8K |
| SessionStart text of the ponytail plugin, with its codebase map | 10,400 | 4K |
| Sandbox description | 9,000 | 4K |
| Goal prompt as command, its echo and the goal condition | 12,500 | 5K |
| Agent list | 6,600 | 3K |
| `CLAUDE.md` + `AGENTS.md` | 6,000 | 2.5K |
| Rest | 1,500 | 0.6K |

- **Correction to the earlier answer in session 20.** It blamed connectors such as Brevo, Cloudflare and
  GitLab for a large part of startup. Their tool definitions are deferred: only names and server
  instructions load [D]. Turning unused connectors off saves roughly 5K to 9K tokens [E], not 34K.
- **Duplicate.** The Cloudflare skills are listed twice, once from the plugin and once from the connector [M].
- The category figures come from a reading a few calls into the session and may be up to 0.5K high.

### 3.2 Orientation and growth

| Session | First request | At first edit | At last merge | End | First `get_usage` |
| --- | --- | --- | --- | --- | --- |
| 20 | 88.6K | 152.0K | 198.1K | not comparable | 93K (start) |
| 19 | 88.8K | 162.6K | 341.9K | 348.3K | 259K |
| 18 | 85.8K | 228.2K | 363.2K | 382.8K | **364K** |
| 17 | 86.6K | 153.6K | 360.7K | 371.7K | **322K** |
| 16 | 86.1K | 219.0K | 330.1K | 337.0K | **310K** |
| 15 | 86.0K | 186.2K | 300.9K | 318.6K | 273K |
| 14 | 86.3K | 182.5K | 275.1K | 277.3K | 263K |

All values [M]; "first edit" is found by a pattern over tool calls, so treat it as approximate. Session
numbers are matched to transcripts by their order and by the usage values recorded in `HANDOFF.md`.

- Orientation (first request to first edit): 63K to 142K, median about 96K.
- Handoff itself (last merge to end): 2K to 20K.
- Reading `progress.json`: 40K to 86K characters per session in sessions 14 to 19, about 13K to 28K tokens [E].
- Single additions of 15K to 40K tokens are common: several large files read in parallel calls. One Bash
  result is capped at about 30,000 characters [D], but parallel results add up.
- The model's own output: 48K to 88K tokens per session.

**Conclusion.** 250K minus 88K startup minus about 96K orientation leaves about 66K for a loop. Most
loops needed 90K to 180K from first edit to merge, so passing 250K inside the loop is the normal case.

## 4. Findings

| ID | Severity | Finding |
| --- | --- | --- |
| C-01 | High | Thresholds are checked only after a merge and enforced nowhere |
| C-02 | High | Validators accept records that contradict git or are empty |
| C-03 | High | Orientation is the largest avoidable cost |
| C-04 | Medium | `progress.json` and `HANDOFF.md` mix current state with an unlimited archive |
| C-05 | Medium | Goal prompt contains steps that cannot be satisfied later |
| C-06 | Medium | The policy is written in seven places and they disagree |
| C-07 | Medium | Compaction behaviour depends on the host and is not recorded |
| C-08 | Medium | A session that dies mid-task leaves only what was committed |
| C-09 | Low | Startup carries unused skills, connectors and repeated text |

**C-01 Late measurement.** Evidence: table 3.2; scenario S2 (recorded usage of 345K passes every check);
the docstring of `handover_stop_check.py` says the thresholds stay the agent's responsibility. Root
cause: D-21 tied the reading to merges, but one loop can use more than 100K. Impact: 5 of 6 sessions ended
above 300K; none passed 400K, but one reached 383K. Correction: section 5.1.

**C-02 Form, not truth.** Evidence: section 4.1. Root cause: `check_handover.py` checks keys, paths,
length and working tree; it never compares claims with git, and it does not check that the prompt names
the next task (only the Stop hook does). Correction: section 5.3.

**C-03 Orientation.** Evidence: section 3.2. Root cause: the prompt says to read whole documents "in
order", so state is rebuilt from narrative; source is then read in large blocks. The prompt that
session 20 wrote for session 21 already says to read selected keys; its effect is not measured yet. Correction: sections 5.2 and 5.4.

**C-04 Mixed records.** Evidence: `progress.json` was 38,653 bytes on 2026-11-30 and 225,395 bytes on
2026-12-22; `evidence` holds about 149,000 characters. `HANDOFF.md` section 2 is 20,274 of about 28,600
characters and is a log of closed sessions; its sections 3 and 4 still name T1.3 and T1.5 as next. The
`handoffHistory` entries all hold the same path. Session results appear in `HANDOFF.md`, `completed`,
`tasks` and `evidence`. Correction: section 5.2.

**C-05 Goal prompt as finish condition.** Evidence: session 20 finished its work, but `/goal` judged the
whole text, including "read in order", and refused to end ten times. Context went from 199K to 234K
between the merge and this audit. That includes reading the two documents late and the audit request
itself. Correction: `/goal` gets only the finish condition; the rest is an ordinary first message.

**C-06 Seven copies.** `AGENTS.md`, `HANDOFF.md` section 1, the `handover` and `merge-pr` skills,
`template.md`, `HANDOVER_TRIGGER_PROPOSAL.md` and the goal prompt. `template.md` still names only 300K and
400K, not 250K, so a prompt generated from it drops the early boundary. Correction: the table lives in
the `handover` skill; the others keep one line and a pointer.

**C-07 Compaction.** The app reports automatic compaction at 97% of 1M [M], and a session reached 382.8K
without compaction [M]. The documentation summary gives a default window of 400K for 1M models, with
compaction at about 367K, and says local desktop sessions depend on version [D-]. If that applies to the
terminal, the same repository would compact there **before** the 400K hard limit. Not tested.

**C-08 Interruption.** Between commits the plan and evidence exist only in the conversation. Scenario S5
shows that the checker notices uncommitted code, but not what it was for.

**C-09 Startup extras.** See section 3.1.

### 4.1 Validator scenarios

Run in a throwaway clone of `0dadaa9`; the working copy was not touched [M].

| # | Simulated state | Stop hook | `check_handover.py` | Noticed? |
| --- | --- | --- | --- | --- |
| S0 | Clean baseline | pass | pass | - |
| S1 | Usage not recorded | pass | pass | **No** |
| S2 | Usage recorded as 345K, session goes on | pass | pass | **No** |
| S3 | Base commit does not exist, "999 passed" | pass | pass | **No** |
| S4 | Task in progress, empty plan and handoff | pass | pass | **No** |
| S5 | Uncommitted source change | pass | fail | Yes, if the checker is run |
| S6 | `nextTask` differs from the prompt | block | pass | Yes, by the hook |
| S8 | `progress.json` is not valid JSON | pass with warning | fail | Yes, if the checker is run |

S7 repeats S6 with `stop_hook_active`: the hook lets the session end, as designed.

### 4.2 Failure and recovery

| Scenario | Today | Should happen |
| --- | --- | --- |
| Large tool response | Seen only at the next manual reading | Hook warns on the next call after a threshold; read by line range |
| Task will not fit before 300K | Loop continues to the merge | Budget check before the loop; at 300K park: commit work in progress, record phase and next step |
| Interrupted during implementation | Only commits survive | `currentTask.phase` and `nextStep` updated at each phase change, with a commit |
| Merge done, usage not recorded | Not noticed (S1) | Checker fails; the value can still be read from the transcript |
| Incomplete handoff | Not noticed (S4) | Checker fails on empty plan, criteria or next step |
| Previous claims are wrong | Found by hand, if at all (S3) | Checker compares SHAs with git; receiver re-runs one check, git and CI win over the record |
| Owner declines more work | Rule exists; hook checks part of it | Keep |
| Session dies | Same as interrupted | Same; `SessionEnd` cannot block and must not be relied on |
| Compaction before handoff | No instructions, no re-orientation | `SessionStart` with matcher `compact` points to the state; re-verify before editing |
| Handoff itself too large | Small today (2K to 20K) | Keep the reserve: start by 300K, finish by 400K |

## 5. Proposed architecture

| Layer | Content | Change |
| --- | --- | --- |
| 1 Core | `AGENTS.md` | Almost none; it is already small |
| 2 On demand | Skills, runbooks | Policy table only in the `handover` skill |
| 3 Durable state | `progress.json` (current), `docs/history/` (closed), ADRs and decision log | Split current from closed |
| 4 Handoff | Goal prompt, short | Separate instructions from the finish condition |
| 5 Verification | `check_handover.py`, `verifier` | Compare with git |

The proposed five-layer direction fits, with one correction: layer 1 is not where the tokens are. The
gain comes from layers 3 to 5.

```mermaid
flowchart LR
    S[Start] --> V[Checker compares record with git]
    V --> B{Loop fits before 300K?}
    B -- no --> H[Handoff]
    B -- yes --> P[Plan, implement, QA, merge]
    P -->|state updated at each phase| D[(progress.json)]
    P --> U[Hook reads usage after tool calls]
    U -->|250K, 300K, 400K crossed| W[One warning per threshold]
    W --> P
    P --> B
    H --> D
```

### 5.1 Monitoring

One new hook script on `PostToolUse`. It reads the last usage entry in the file named by the hook field
`transcript_path` [D] and adds one short message when 250K, 300K or 400K is crossed.

- Why the transcript: no hook input field carries current usage [D-]; hooks cannot call `get_usage`; the
  status line has `context_window.total_input_tokens` [D], but desktop support was not found.
- Reliability: in 13 paired readings `get_usage` was 0.1K to 5.6K above the last request in the
  transcript [M]. The hook would be slightly low, which is acceptable.
- Limits: the transcript format is internal and can change, so the script must fail open and have a test.
- It warns; it does not block. Blocking at 400K could stop the handoff itself.
- `get_usage` stays the value that is recorded: at start, before each loop, before QA, after merge, at handoff.

Not proposed: `InstructionsLoaded` (its output is discarded [D-]), `StopFailure` and `SessionEnd` (cannot
block [D-]). `PreCompact` can block [D-], but blocking near a full window risks a dead session.

### 5.2 Records

- `progress.json` keeps the current phase, task, next task, open backlog, open risks and the last two
  sessions of evidence. Closed evidence moves unchanged to `docs/history/evidence/session-<n>.json`.
- `HANDOFF.md` keeps the environment facts and working notes that still hold. The session log moves to
  `docs/history/`; the outdated sections 3 and 4 go with it.
- Expected effect: `progress.json` from 225 KB to about 80 KB [E].
- Done in session 23 (phase 3): `progress.json` went from 246,661 bytes to about 30 KB, `HANDOFF.md` from 28,703 to
  about 5 KB. The closed task, backlog, risk and blocker entries are in `docs/history/progress-archive.json`, the
  session log in `docs/history/SESSION_LOG.md`. The `handover` skill keeps two sessions live.

### 5.3 Validators

`check_handover.py` additionally fails when `baseCommit` does not exist or is not an ancestor of the
branch, the prompt does not name `nextTask.id`, a task in progress has no plan, criteria or next step, or
`context.tokensUsed` is missing or belongs to another session. It warns above 300K.

Test counts cannot be proved by a script. The receiver re-runs one check, and CI evidence is cited by run ID.

### 5.4 Compaction or handoff

| | No compaction | Controlled compaction | Handoff |
| --- | --- | --- | --- |
| Information loss | None, until the window fills | Uncontrolled detail loss in a summary | Only what was not recorded |
| Cost | Grows every turn | One summary, startup kept | About 88K startup plus orientation |
| Recovery | Good until the session dies | Cannot be audited | Verifiable from git |
| Best for | One loop that fits | Finishing a step when a handoff is impossible | Every task boundary |

Recommendation: handoff at task boundaries stays the default, which matches the owner's preference.
Compaction is acceptable only when the state is already committed and the remaining step is small. After
any compaction, re-verify with the checker before editing. Avoid it during implementation, QA or merge.

### 5.5 How often the author runs checks

Requested by the owner on 2026-12-22, for phase 1:

- While working, the author runs only the tests for what changed.
- Before review, the author runs the full verification minimum once. After corrections, run again only
  what the corrections affect.
- Risky changes (authentication and authorization, data, migrations, dependencies, CI, realtime
  delivery) keep the full checks, as often as needed.
- Unchanged: the independent review, CI on every push, a failing test before a fix, and the check that
  the next session re-runs.

Expected effect: less time and plan usage. The context saving is small, because test output is already
short. Source: the "Getting the most out of Opus 5.6" post (read as a summary), adapted to this project.

## 6. Context policy

**Keep 250K / 300K / 400K unchanged.** The overruns come from late measurement, not wrong numbers. A lower
limit would leave no room for a loop, and a higher one would hide the cause.

Two additions, both stricter than today:

1. **Budget check before a loop.** Start only if `tokensUsed` plus the expected loop cost stays at or below
   300K. Use 110K as the first expected value [E] and correct it from recorded data.
2. **Readings at phase boundaries**, not only after a merge.

A consequence to accept: most sessions will do one task loop. That is already the case in practice, and
large tasks such as T3.6 must be split.

## 7. Handoff protocol

**The outgoing session preserves**

1. Branch, head SHA, base SHA, and every uncommitted path (preferably none).
2. Task ID, phase, plan, criteria, and one concrete next step (file and action).
3. Decisions with their reason, in the decision log.
4. Evidence: command, result, commit SHA; CI run ID; what was not run and why.
5. Open owner decisions and known limits.
6. `context.tokensUsed` with the session number.

**The incoming session verifies before editing**

1. `check_handover.py` passes.
2. `git status`, branch and head match the record; the named merge commits are in `develop`.
3. One recorded check gives the recorded result.
4. For a merged task: the pull request state and CI result, read with `gh`.
5. On any mismatch: git and CI win; record the correction first, then continue. If work seems lost, ask the owner.

Everything else is read only when the task needs it.

## 8. Roadmap

Each phase is its own pull request with independent QA. Hooks and scripts under `.claude/` must be applied
or explicitly approved by the owner (D-26). Rollback is a revert of that pull request.

| Phase | Content | Files | Tests and acceptance |
| --- | --- | --- | --- |
| 1 Prompt and policy text | Finish condition separate from instructions; policy table in one place; template fixed; rule from 5.5 | `handover/SKILL.md`, `template.md`, `merge-pr/SKILL.md`, `verify/SKILL.md`, `AGENTS.md`, `HANDOFF.md` section 1, goal prompt | `/goal` text holds only checkable results; the table exists once; the rule from 5.5 is in the `verify` skill only, with a pointer from `AGENTS.md`; Stop hook tests pass |
| 2 Validators | Checks from 5.3 | `check_handover.py`, a new test file beside it | S1, S3 (SHA) and S4 fail, S2 warns, S0 passes |
| 3 Records | Archive closed evidence and session log | `progress.json`, `HANDOFF.md`, `docs/history/` | Archived JSON equals the original values; all validators pass; `progress.json` below 100 KB |
| 4 Monitoring | Usage hook; readings and budget check in the skills | New `.claude/hooks/context_budget.py` and test, `.claude/settings.json` | Warns once per threshold; fails open on a broken transcript; within 6K of `get_usage` |
| 5 Startup extras (owner settings) | Turn off unused connectors and plugins; optionally lower the skill list budget | User or project settings | First request at least 8K tokens lower |

Phase 1 has the best ratio of effect to risk. New files: one hook, two test files and the archive.

Success is judged over the next five sessions: first reading above 300K never happens; no session ends
above 350K; median context at first edit is 150K or less (now about 183K).

## 9. Outstanding risks and owner decisions

Not verified:

- The automatic compaction default outside the desktop app (C-07). Check with `/context` in a terminal session.
- Parts of the hooks, model-config, MCP and settings documentation were available only as summaries ([D-]).
- How many tokens each MCP server costs: only the total could be measured.
- Whether reading selected keys of `progress.json` lowers orientation cost. Session 21 will show it.
- Seven sessions on one project are a small sample.

Owner decisions (all answered on 2026-12-22, D-37):

1. Approve the roadmap, all of it or by phase.
2. Phases 2 and 4 change scripts and a hook: may the agent write them for review, or does the owner apply them?
3. Which phases are done before T3.6? The work as a whole goes first (D-36).
4. Which connectors and plugins does this project need?

## 10. Corrections from session 21

Session 21 recomputed the first request, session end and first `get_usage` values in 3.2 for sessions
14 to 20 from the transcripts and compared the record sizes; they hold (session 20 ended at 297.9K).
Three points change an approved phase:

1. **Phase 1.** The file list lacks `docs/harness/HANDOVER_TRIGGER_PROPOSAL.md`, which holds a second copy
   of the table. Without it "the table exists once" cannot be met. Included in phase 1.
2. **Phase 2, session check.** The checker cannot know which session runs it, and the incoming session
   runs it on a record that rightly belongs to the previous one. Compare `context.session` with the last
   `handoffHistory` entry instead of with "this session". Compare session numbers, because `from` is free
   text, and define the case where a running session has recorded a reading before its handover.
3. **Phase 2, task in progress.** `currentTask.status` is free text, so a script cannot tell whether a
   task is in progress. Phase 2 must first define `currentTask.phase` with fixed values, and `nextStep`.

Also, the readings at phase boundaries and the budget check (section 6) are plain text but are listed in
phase 4, so phases 1 to 3 alone do not fix C-01. The owner moved both into phase 2 (D-38).

First measurement of selective reading (session 21): first request 84.8K, 138.6K when planning started,
about 146K at the first policy edit. The median in 3.2 was about 183K.

## Sources

- https://code.claude.com/docs/en/how-claude-code-works, /context-window, /hooks, /statusline, /memory,
  /skills, /mcp, /model-config, /env-vars, /tools-reference, /costs, /desktop, /changelog (read 2026-12-22)
- https://claude.dev/blog/getting-the-most-out-of-opus-5-6/ (read 2026-12-22, summary only)
- Transcripts of sessions 14 to 20 of this project; `git log` of `progress.json`; the files named above
