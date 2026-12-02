/goal Continue the Social-development modernization as session 6. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only when a task needs them.
2. Run git status / branch / log. Session 5 merged T1.3 (PR 55) and its handover (PR 56), then applied the owner's D-15/D-17 settings. It ended on branch chore/github-settings-d15-d17 (from develop@4138564; all work committed, branch.uncommitted empty); check with gh pr list whether its PR is merged. If it is still open, finish it with the merge-pr skill first. Do not reset, clean, stash-drop or overwrite anything. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits only, required CI checks).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (dotnet test of tests/MessagingApp.Tests, recorded 232 passed / 12 skipped).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md "Inside the Claude Code sandbox" (dotnet -m:1 and -p:EnableSourceControlManagerQueries=false, per-project vulnerable listing) and HANDOFF.md section 2 (gh and git push only as the first word of a command, no pipes or heredocs with gh, CI wait with gh run watch, verifier cannot run gh). Masked hidden files (.env.example, .bashrc, .idea and similar) are not edits.

GOAL
1. D-21 (accepted 2026-12-02; the owner authorized the agent to implement it): implement docs/harness/HANDOVER_TRIGGER_PROPOSAL.md as proposed, and update merge-pr gate 5, which still says protection is off. .claude/ settings, skills and hooks are write-protected inside the sandbox: never loosen the sandbox; if a write is refused, give the owner the exact change. Plan in progress.json -> implement -> independent QA (verifier agent, qa-review skill) -> PR into develop -> merge-pr.
2. Roadmap T1.4 (docs/modernization/ROADMAP.md Phase 1 table; F-18, F-25 in docs/modernization/AUDIT_FINDINGS.md; docs/adr/0005-quality-and-security-gates.md): CI gates in report mode, pinned toolchains (new SDK and Node version pin files, engines), GitHub Node 20 to 24. Same loop: plan -> implement -> verify skill -> independent QA (second pass after corrections) -> PR -> merge-pr -> record.

OPEN OWNER ITEMS (ask; do not decide)
- T1.7 path decided (D-22): the owner obtains a Six Labors license key and adds it as a CI secret; agents never handle the value. Exception E-01 expires 2027-03-01.
- D-07 (keep SQL Server, MongoDB, Redis) is still Proposed; ask only when a task depends on it.

GUARDRAILS
- Gate G0 approved; Phase 1 tasks only. T1.4 changes CI and toolchain files only: no product code, no dependency bump beyond the pins it names, no schema change, no formatter run. New gates start in report mode. Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; report type and location only. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Watch context use (get_usage after every merge). At 300K tokens stop starting new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md).

DONE WHEN
D-21 is implemented and merged, and T1.4 meets its ROADMAP row with existing checks green (build, 232 tests, lint, type-check, web build, E2E in CI); each has an independent QA accept on its PR head, is merged with merge-pr, and progress.json reflects evidence and the next task.
