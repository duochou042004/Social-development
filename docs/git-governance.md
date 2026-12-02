# Git Governance

> Owner directive 2026-11-30. Adapted from the owner's eng-lms governance
> (https://github.com/duochou042004/eng-lms, `docs/git-governance.md`) to this repository, which
> uses `main` instead of `master`; its merge-gate script is replaced here by the agent
> merge procedure `.claude/skills/merge-pr/SKILL.md`. Branch model source:
> `.github/copilot-instructions.md` ("Git Branching Strategy & Workflow"). Tooling: git and the
> GitHub CLI (`gh`).

## 1. Branch model

| Branch | From | Into | Naming | Lifetime |
| --- | --- | --- | --- | --- |
| `main` | n/a | n/a | n/a | permanent; production; only release and hotfix merges |
| `develop` | `main` | n/a | n/a | permanent; integration |
| `feature/<task-id>-<slug>` | `develop` | `develop` | `feature/T1.2-image-limits` | deleted after merge |
| `fix/<task-id>-<slug>` | `develop` | `develop` | `fix/T3.2-group-removal` | deleted after merge |
| `docs/...`, `chore/...` | `develop` | `develop` | `docs/modernization-assessment` | deleted after merge |
| `qa/<task-id>` | `develop` | `develop` | `qa/T1.1` | deleted after merge |
| `release/<x.y.z>` | `develop` | `main` and `develop` | `release/1.0.0` | deleted after release |
| `hotfix/<x.y.z>` | `main` | `main` and `develop` | `hotfix/1.0.1` | deleted after release |

`master` is treated like `main` wherever rules name protected branches. The remote branch
`preventive` (seen 2026-11-30, same commit as `develop`) is outside this model; the owner decided
to leave it where it is, and agents take no action on it (D-16).

## 2. Commits

Conventional Commits (`feat|fix|docs|test|refactor|perf|build|ci|chore(scope): summary`,
imperative, at most 72 characters); the body explains why. Agent-authored commits end with the
co-author line the environment requires. Commit message text goes in single quotes or a quoted
heredoc (`<<'EOF'`), because the guard hook checks backticks and `$(...)` inside double quotes.

## 3. Pull requests and merging

- One task, one pull request into `develop` (or `main` for release and hotfix branches), merged on
  GitHub only after every quality gate passes (see "Automated merge and cleanup" below).
- Agents open the pull request from a topic branch into `develop` themselves once the task has an
  independent QA accept, and turn on Auto-fix for it, without asking the owner (D-19). A pull
  request into `main` (release or hotfix) still asks the owner. Issues, comments and pipelines
  still need the owner's explicit approval.
- Merge with a merge commit (the `--no-ff` equivalent), so a task can be reverted with one
  `git revert -m 1`. No squash or rebase merges into `develop` or `main`.
- No local merges into `develop` or `main`, and agents do not run `git merge` at all. Agents
  update a branch with `git pull --ff-only` (or `--rebase` on their own topic branch), never a
  plain `git pull` that could create a merge commit. To catch up
  with `develop`, use `gh pr update-branch <n>` (a new head commit; re-run QA afterwards) or ask the
  owner.

### Automated merge and cleanup (owner decision D-12, 2026-11-30)

Agents merge and clean up on their own once a pull request is verified; the owner does not merge
by hand and is informed afterwards. The procedure, with the exact commands, is the project skill
`.claude/skills/merge-pr/SKILL.md`. In short:

1. **Gates, all required**: the pull request is open and not a draft; the target is `develop`
   (or `main` only for `release/`/`hotfix/` with the owner's `RELEASE-APPROVED <x.y.z>` comment;
   agents use the owner's GitHub account, so the guard hook stops agents from writing that
   comment or approving a pull request through `gh`, D-13); the roadmap gate allows the
   change; every CI check on the head is green (`gh pr checks`); the branch is mergeable and not
   behind its base (checked with the GitHub compare API, `behind_by` 0, because GitHub only
   reports "behind" when branch protection requires it); an independent QA verdict `accept`
   exists for the reviewed head commit, and since then only that verdict was added to
   `progress.json` (checked by `.claude/skills/merge-pr/scripts/verdict_only.py`; corrections
   need a short re-check first); any other required review is
   complete; docs and `progress.json` are updated; no work remains on the local topic branch.
   If any gate fails, the agent does not merge and reports why.
2. **Merge**: `gh pr merge <n> --merge --delete-branch --match-head-commit <verified-sha>`
   (merge commit, remote branch deleted, pinned to the verified head).
3. **Clean up**: if the head branch is checked out here, gh itself switches to the base branch
   and runs `git pull --ff-only`; it force-deletes the local topic branch (`git branch -D`, outside the sandbox and the guard
   hook); the "no remaining local work" gate is what makes that safe. The agent then finishes
   what gh skipped: switch to the base branch, `git pull --ff-only`, `git branch -d` if the
   branch still exists (agents never run `-D` themselves), `git fetch --prune`.
4. **Notify**: report the pull request merged, the target branch, the merge commit and the
   deleted branch, and record the same in `progress.json`.

`gh pr merge` is deliberately not denied in `.claude/settings.json`. Once the owner enables branch
protection with required status checks (F-30, K-15), GitHub will refuse a merge with failing
checks even if an agent's gate check is wrong; until then the merge-pr gates are the only control.
Enabled 2026-12-02: ruleset 28564515 requires the three CI checks on `main` and `develop`.

## 4. Agent push rules (enforced locally)

| Rule | Enforced by |
| --- | --- |
| Push only to topic branches: `feature/`, `fix/`, `docs/`, `chore/`, `qa/`, `release/`, `hotfix/` | `.claude/hooks/guard_bash.py` |
| No push to `main`, `master` or `develop`, no tag push, no `--all`/`--mirror`, no force push | `.claude/hooks/guard_bash.py`; force push also `permissions.ask` |
| Pushes to topic branches need no owner confirmation (D-19); force pushes keep the template ask. The owner removed `Bash(git push)` and `Bash(git push *)` from `permissions.ask` and added `git push *` to `sandbox.excludedCommands` (2026-11-30) | `.claude/settings.json` `permissions.ask` and `sandbox.excludedCommands`. Observed 2026-11-30 after the owner's edit: a bare `git push` still ran inside the sandbox and failed on credentials (the pattern `git push *` needs an argument); `git push origin <branch>` ran outside it and succeeded, so agents push with an explicit remote and branch |
| No `git merge` | `.claude/settings.json` `permissions.deny` and the hook |
| No approvals by agents: `gh pr review --approve`, approving reviews through `gh api`, and `RELEASE-APPROVED` in anything a `gh` write command sends (arguments, field values, body or input files, stdin) are refused; a body file the hook cannot read is refused too (agents run `gh` as the owner's account) | `.claude/hooks/guard_bash.py` (D-13) |
| Agents never print the owner's GitHub token: `gh auth token`, `gh auth status --show-token`, `gh auth git-credential`, `gh config get` of a token, `git credential fill` are refused | `.claude/hooks/guard_bash.py` (D-14) |
| Merging a pull request only after every gate in section 3 holds | `.claude/skills/merge-pr/SKILL.md` (procedure; `gh pr merge` is not blocked) |
| GitLab mirror exception: `develop`/`main`/`master` may be pushed to a remote named `gitlab` only as the exact `origin/<branch>` tracking ref (`git push gitlab origin/develop:develop`), never forced | `.claude/hooks/guard_bash.py` |

These rules travel with the repository: a fresh `gh repo clone` gets them from `.claude/`
without an install step. The hook's known limits are in `docs/harness/README.md` section 8.

GitLab copy: a GitLab project exists (H-1, finding F-30) but this checkout has no `gitlab` remote
and the repository has no sync script; the mirror exception above only matters once one is added.
GitHub (`origin`) is the only place where work is merged.

## 5. Releases and tags

`release/x.y.z` from `develop`, then a pull request into `main` (merge commit), an annotated tag
`vX.Y.Z` created by the owner, and `main` merged back into `develop` through a pull request.
Agents do not push tags. Tags are never moved or deleted.

## 6. Housekeeping

Merged branches are deleted on the remote and locally by the merge procedure
(`gh pr merge --delete-branch`, which also deletes the local branch; `git branch -d` only if it
is still there). Run `git fetch --prune` regularly.

## 7. Repository state (verified 2026-11-30)

- `https://github.com/duochou042004/Social-development` is **public**; default branch `main`;
  remote branches `main`, `develop`, `preventive` (checked with `gh repo view` and the GitHub
  REST API).
- Branch protection is available for public repositories and is the server-side guarantee. On
  2026-11-30 it was **not yet enabled** (`gh api .../branches/develop/protection` returned 404);
  the owner will enable it on `main` and `develop` (finding F-30). Until then the local rules in
  section 4 are the only guard against a direct push. Enabled 2026-12-02 (ruleset 28564515, below).
- The local rules stay active after protection is enabled, as defense in depth for every clone.
- Repository merge settings (2026-11-30): merge commits, squash and rebase merges all allowed;
  automatic branch deletion off. The owner decided on 2026-11-30 (D-15) to enable protection on
  `main` and `develop` with required status checks and to disable squash and rebase merges; until
  a `gh` read-back confirms it, treat protection as not active. The merge procedure uses `--merge`
  and `--delete-branch` either way.
- Applied and read back on 2026-12-02 (session 5): repository ruleset `protect-main-develop`
  (id 28564515, active, no bypass actors) on `main` and `develop` blocks deletion and
  non-fast-forward pushes, requires a pull request (merge method `merge` only, 0 approvals,
  because GitHub does not let the account approve its own pull requests) and the checks
  `Backend (build + test)`, `Frontend (lint + typecheck + build)` and `E2E (Playwright)` on an
  up-to-date branch. Repository merge settings: merge commits only. Dependabot alerts and
  security updates, secret scanning and push protection are enabled (D-17).
