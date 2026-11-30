---
name: qa-review
description: Independent QA (verifying harness) procedure for the Social-development repository. Use when reviewing a finished task loop before it is marked done, when asked for an independent review or verdict, or when verifying a handover record at session start. Read-only; produces an accept or reject verdict with numbered corrections for progress.json.
---

# QA review (verifying harness)

Implements the verifying-harness side of `docs/harness/README.md` (ADR-0006). Run it as the
`verifier` subagent (`.claude/agents/verifier.md`) or as a separate session. The author of the
change must not run it on their own work.

## Inputs

- Task ID and its acceptance criteria (`progress.json` `currentTask`, or the backlog item in
  `docs/modernization/ROADMAP.md` / `docs/modernization/HANDOFF.md`).
- The plan and allowed scope (`currentTask.plan`, or the caller's message).
- The executing harness's outputs: diff or `branch.uncommitted` list, evidence, self-check,
  handoff record.

Missing output is itself a reject reason (correction: "provide X").

## Procedure

1. **State.** Run `git status --porcelain`, `git branch --show-current`, `git diff --stat` (and
   `git diff --stat <base>...HEAD` if committed). Inside the Claude Code sandbox, hidden files
   shown as modified or untracked may be character-device masks; check with `ls -l` before
   counting them as changes.
2. **Scope.** List changed files. Each must be in the plan or justified there. Flag product-code,
   dependency, schema, CI or deployment changes made while a roadmap gate forbids them
   (`docs/modernization/ROADMAP.md`).
3. **Re-run checks.** For code changes, run the minimum from `.claude/skills/verify/SKILL.md`
   (or the subset the task names). For documentation, re-run every command whose result the
   change records, and check each factual claim against the code or command output. For
   validators in the change (for example `.claude/hooks/test_guard_bash.py`,
   `.claude/skills/handover/scripts/check_handover.py`), run them and try at least two inputs
   the author did not test.
4. **Criteria.** Mark each acceptance criterion verified, failed, or not verifiable (reason).
5. **Guardrails.** Check `AGENTS.md` hard guardrails: no secrets printed or committed, no
   destructive commands in docs without warnings, no claimed check that was not run, no emoji.
6. **Verdict.** Accept only if every criterion is verified or explicitly not verifiable with a
   reason the owner can accept, and no scope or guardrail problem remains. Otherwise reject with
   numbered corrections.

Guard and validator tasks (hooks, checker scripts): accept when the agreed suite of realistic
commands passes and every known limit is documented (`docs/harness/README.md` section 6). Report
other bypasses as non-blocking corrections (add to the suite or to section 8); reject only for a
spelling an agent would plausibly use in normal work, or a false positive that breaks normal work.

Reject loops: at most two. After the second reject on the same task, stop and tell the caller
to ask the owner. Documentation tasks may be accepted with listed factual corrections applied
afterwards (record that they were not re-reviewed); code changes need a second pass after
corrections.

## Output

Return exactly this JSON object (the caller appends it to the task's `independentQA` list in
`progress.json`):

```json
{
  "task": "<task ID>",
  "date": "<YYYY-MM-DD>",
  "reviewer": "<which agent or session; not the author>",
  "headSha": "<for a pull request: the PR head commit reviewed, with a clean working tree and HEAD equal to the PR headRefOid; otherwise 'not applicable (uncommitted)', which the merge-pr skill refuses>",
  "result": "accept | reject",
  "reRun": "<commands re-run and their results>",
  "criteria": {"<criterion>": "verified | failed | not verifiable: <reason>"},
  "scope": "<files outside the plan, or none>",
  "corrections": ["1. <file:line or section>: <problem> -> <fix>"],
  "notVerifiedByQA": "<what could not be re-run and why>"
}
```
