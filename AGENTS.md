# Agent Rules and Handoff

Rules for AI coding agents (Claude Code, Copilot, others) and human contributors working on
this repository. `.github/copilot-instructions.md` still applies for style (no emoji, error
handling, Conventional Commits, Git flow); where it conflicts with this file on architecture or
process, this file wins because it reflects accepted decisions in `docs/adr/`.

## Start of every session

1. Read by key from `progress.json` (current phase, active task, blockers, next task) and the last
   session entry in `docs/modernization/HANDOFF.md` section 2, not the whole files.
2. Read the task's spec, and `docs/modernization/README.md` and ADRs only where the task needs them.
3. Run `git status`, `git branch --show-current`, `git log --oneline -10`. Preserve any
   uncommitted work you did not create; ask before touching it.

## Hard guardrails

- Never `git reset --hard`, `git clean`, force-push, rewrite published history, or discard work.
- Commit and push your own verified work on topic branches without asking (D-19). Branch from
  `develop` (`feature/*`, `fix/*`, `chore/*`, `docs/*`); Conventional Commits; PR into `develop`.
  Stage explicit paths only and scan staged changes for secrets before each commit.
- No destructive database, migration, deployment or data-changing commands. No
  `docker compose down -v` without explicit instruction.
- Never print, copy or commit secret values. Refer to secret locations and types only.
- Do not start product-code changes for a roadmap phase before its gate is approved
  (see `docs/modernization/ROADMAP.md`). Phase 0 ended with documentation only.
- Do not add features while doing modernization work. Preserve public contracts listed in
  `docs/modernization/FEATURE_MAP_AND_CONTRACTS.md`; change them only additively.
- Never bulk-upgrade dependencies. Follow `docs/runbooks/DEPENDENCY_SECURITY_PATCHING.md`.
- Never claim a check passed unless you ran it in this session; record "not run" and why.

## Task loop

1. **Plan**: scope, files, tests to add, acceptance criteria, rollback. Write it in the PR or
   in `progress.json` `currentTask.plan`.
2. **Implement**: smallest change that meets the plan. Tests first for behavior changes.
3. **Independent QA**: a different reviewer or agent session re-runs
   `docs/runbooks/LOCAL_VERIFICATION.md`, checks the diff against scope, and records results.
4. **Record**: update `progress.json` (status, evidence, decisions, risks, next task) and, for
   decisions, `docs/modernization/RISK_DECISION_LOG.md`.

## Harness-to-harness (HoH) workflow

Accepted in ADR-0006; details in `docs/harness/README.md`.

- Every task loop is a harness: fixed inputs (goal prompt, task spec with acceptance criteria,
  `progress.json`, allowed scope) and required outputs (diff or `branch.uncommitted` list,
  evidence, self-check, handoff record). Missing output means the task is not done.
- A task is done only when a verifying harness that did not write it accepts it: the `verifier`
  subagent or a separate session, following the `qa-review` skill. The author never records its
  own verdict. At most two reject loops, then ask the owner.
- Use the `verify` skill for the verification minimum and for how often to run checks, and the
  `handover` skill for the context thresholds.
  A new session first verifies the handover record (`git status` against `branch.uncommitted`,
  files named in the goal prompt, one recorded check re-run) before new work.
- Work inline first; use a subagent only for independent review. Resume an existing reviewer
  for a second pass instead of creating a new one.
- Git rules are in `docs/git-governance.md`. Push only to topic branches (`feature/`, `fix/`,
  `docs/`, `chore/`, `qa/`, `release/`, `hotfix/`); never to `main`, `master` or `develop`, never
  tags; never run `git merge` (merges go through GitHub pull requests). Pushes to topic branches,
  pull requests from a topic branch into `develop` after an independent QA accept, and Auto-fix
  on those pull requests need no owner confirmation (D-19); a pull request into `main` asks. Merge a pull request yourself, but only through the `merge-pr` skill once every
  gate holds (green CI, fresh independent QA accept, up to date, records updated); then clean up
  the branch and report the merge to the owner. Never approve a pull request and never write
  `RELEASE-APPROVED`: you act through the owner's GitHub account, and the hook refuses both. Never
  print the GitHub token (`gh auth token` and similar are refused). `.claude/hooks/guard_bash.py` (active) blocks these pushes, merges, force pushes,
  history rewrites and volume or database deletion. Do not try to get around a block; ask the
  owner. Put commit and PR text in single
  quotes or a quoted heredoc (`<<'EOF'`), because the hook checks commands inside backticks and
  `$(...)` in double quotes.

## Context hygiene and handover

- Large historical transcripts and closed records (evidence, session log) live in `docs/history/`; do
  not load them unless needed.
- Prefer the curated docs: `docs/modernization/*`, `docs/ARCHITECTURE.md`,
  `docs/RISK_AND_ISSUES.md`, `docs/DEVELOPMENT_PLAN.md`.
- Never rely on chat history or session memory across sessions; the repository is the record.
- Context thresholds: at 250K tokens finish the current task loop and hand over, at 300K start
  nothing new, by 400K the handover is complete. The table and the checklist are only in
  `.claude/skills/handover/SKILL.md`.
- Agents must not loosen their own sandbox, permissions or hooks; propose such changes to the
  owner instead.

## Verification commands

See `docs/runbooks/LOCAL_VERIFICATION.md`. Minimum before any PR: backend build + tests,
frontend lint + type-check + build, and both dependency audits. How often to run what:
`.claude/skills/verify/SKILL.md`.
