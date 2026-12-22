---
name: merge-pr
description: Merge a verified pull request and clean up its branch for the Social-development repository. Use when a task's pull request has green CI and an accepted independent QA verdict, or when asked to merge, finish or land a PR. Checks every quality gate, merges with a merge commit pinned to the verified head, deletes the remote and local topic branch, updates the base branch, and reports to the owner. Stops without merging if any gate fails.
---

# Merge a verified pull request

Implements the automated merge policy in `docs/git-governance.md` section 3 (owner decision
D-12). The owner does not merge by hand; the agent merges once every gate below holds, and
otherwise stops and reports. Run commands that start with `gh` as their own Bash call (no
`cd ... &&` prefix): only commands starting with `gh` run outside the sandbox. Owner login:
`duochou042004`.

## 1. Gates (all must hold; on any failure, stop, do not merge, report which gate failed)

Read the pull request once and reuse the values:

```bash
gh pr view <n> --json number,title,url,state,isDraft,baseRefName,headRefName,headRefOid,mergeable,mergeStateStatus
```

1. **Open and ready**: `state` is `OPEN`, `isDraft` is false.
2. **Allowed target**: `baseRefName` is `develop` for task branches (`feature/`, `fix/`, `docs/`,
   `chore/`, `qa/`). A pull request into `main` is allowed only from `release/` or `hotfix/`, and
   only with the owner's approval: a comment whose first line is `RELEASE-APPROVED <x.y.z>` by
   author login `duochou042004`, with `createdAt` later than the head commit's `committedDate`
   (an approximation of push time; `gh pr view <n> --json comments,commits`). A note in
   `progress.json` does not count. Agents run gh as that same account (checked 2026-11-30:
   `gh api user` returns `duochou042004`), so GitHub cannot tell the owner's comment from an
   agent's, and it blocks approving reviews on the account's own pull requests. Agents never
   write `RELEASE-APPROVED` and never approve a pull request; the guard hook refuses both when
   done through `gh` (D-13; limits in `docs/harness/README.md` section 8). Only the owner posts
   the approval.
3. **Roadmap gate**: the change is allowed by the current gate in `docs/modernization/ROADMAP.md`
   (for example, no product code while G0 is open).
4. **CI green on the head**: `gh pr checks <n> --json name,state,bucket`. There is at least one
   check, no check is in bucket `fail`, `pending` or `cancel`, and at least one is `pass`.
   `skipping` is acceptable only for a job whose `if:` condition excludes this pull request.
   A nonzero exit code (8 means checks are pending) means "not green": stop or wait, do not
   treat it as a tool error.
5. **Up to date and mergeable**: `mergeable` is `MERGEABLE` (`CONFLICTING`: stop; `UNKNOWN`,
   common right after a push: wait about 10 seconds and read once more, then stop). Since
   2026-12-02, ruleset `protect-main-develop` (id 28564515, D-15) protects `main` and `develop`:
   changes only through a pull request, merge commits only, no deletion or force push, and the
   required checks `Backend (build + test)`, `Frontend (lint + typecheck + build)` and
   `E2E (Playwright)` with strict mode (the branch must be up to date). GitHub therefore reports
   `mergeStateStatus` `BEHIND` and refuses the merge of a branch that is behind. Still check
   directly, because the agent must not rely on the server alone and the ruleset can change:

   ```bash
   gh api repos/duochou042004/Social-development/compare/<baseRefName>...<headRefOid> --jq .behind_by
   ```

   It must print `0`, and `mergeStateStatus` must not be `BEHIND`. Otherwise run
   `gh pr update-branch <n>` (it creates a merge commit on the topic branch); that creates a new
   head, so CI (gate 4) and QA (gate 6) must pass again before merging. `BLOCKED` usually means
   required checks are pending or failed, which `update-branch` does not fix: go back to gate 4,
   or stop and report. If one of the three
   required check names does not appear in gate 4 for this head, stop and report: a CI change
   renamed or removed a required job, and the owner must update the ruleset or the job name must
   be restored (`gh api repos/duochou042004/Social-development/rulesets/28564515` shows the list).
6. **Fresh independent verdict**: `progress.json` on the pull request head has an `independentQA`
   entry for this task with `result` `accept`, a `reviewer` that is not the author, and `headSha`
   equal to a commit of this pull request that the reviewer checked (not
   `not applicable (uncommitted)`). Between `headSha` and `headRefOid` only the verdict may have
   been recorded; check it with the script in this folder, which compares the two
   `progress.json` versions as JSON (only `updated` and entries appended to lists under
   `evidence` may differ, and no other file may change):

   ```bash
   python3 -I .claude/skills/merge-pr/scripts/verdict_only.py <headSha> <headRefOid>
   ```

   It must print `PASS` (exit 0).

   Corrections applied after a review change other files, so they need a short re-check by the
   verifier with a new `headSha` before merging, also for documentation tasks. Any other review
   the task's acceptance criteria require (for example security or docs) meets the same rule.
   The `reviewer` field is self-declared: this gate relies on the HoH workflow in `AGENTS.md`, it
   is not a technical control.
7. **Records updated**: the pull request diff includes `progress.json`, and docs where the task
   changes behavior or process.
8. **No remaining local work** on the topic branch, because `gh pr merge --delete-branch` (gh
   2.106, read from its source) force-deletes the local branch with `git branch -D` and removes a
   linked worktree that has it checked out, outside the sandbox and outside the guard hook:
   - `git status --porcelain` is empty (ignore sandbox masks of hidden files, see
     `docs/modernization/HANDOFF.md` section 2);
   - the local branch head equals `headRefOid` (`git rev-parse <headRefName>`);
   - no linked worktree has the branch checked out (`git worktree list --porcelain`).

   If any of these fails, the task is not finished: stop and report.

## 2. Merge

Merge commit only (no squash, no rebase), pinned to the verified head so nothing pushed after
the gate check can be merged:

```bash
gh pr merge <n> --merge --delete-branch --match-head-commit <headRefOid>
```

What gh does with `--delete-branch` (gh 2.106): deletes the remote branch; if the head branch is
checked out here, switches to the pull request's base branch and runs `git pull --ff-only`;
deletes the local head branch with `git branch -D`. Gate 8 is what makes that force-delete safe.
Record the merge commit: `gh pr view <n> --json mergeCommit,mergedAt`.

## 3. Clean up (finish whatever gh did not)

Inside the Claude Code sandbox, `.claude/` settings, skills, hooks and agents are write-protected.
If the local base branch predates them (as `develop@8c6fe40` did for PR 47; `main` until a release
brings `.claude/` there), `git switch` and
`git pull --ff-only` cannot replace them and abort; nothing is lost. Stop and give the owner the
exact command to finish outside the sandbox (seen with PR 47, 2026-11-30); do not rerun it
outside the sandbox yourself.

1. If the current branch is not `<baseRefName>`: `git switch <baseRefName>`.
2. `git pull --ff-only`. If it is not a fast-forward, stop and report; never merge locally.
3. If `git branch --list <headRefName>` still shows the branch (gh skipped the local delete),
   delete it with `git branch -d <headRefName>`; lowercase `-d` refuses to delete unmerged work,
   never use `-D` yourself.
4. `git fetch --prune` so the deleted remote branch disappears locally.

## 4. Report to the owner

One short message, also appended to `progress.json` evidence of the task:

```text
Merged PR #<n> "<title>" into <base> (merge commit <sha>, <url>).
Deleted branch <headRefName> on origin and locally; working copy is on <base> at <sha>.
```

With the merge record (D-21, `.claude/skills/handover/SKILL.md` "When" and "Steps"): call
`get_usage` and record `context.tokensUsed` in the merge evidence, and rewrite the START, GOAL
and DONE WHEN sections of `docs/modernization/handoff/NEXT_SESSION_GOAL.md` for the new `nextTask`. Then
act on the reading as the table in that skill says, before starting another task loop.

If a gate failed, report instead: the pull request, the gate that failed, and what is needed.
For a release merged into `main`, remind the owner that tagging and the back-merge into
`develop` follow `docs/git-governance.md` section 5.
