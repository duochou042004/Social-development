/goal Continue the Social-development modernization as session 8. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only as needed.
2. Run git status / branch / log. Session 7 merged T1.5 (PR 72), T1.7 (PR 74) and NPM-WS-2026-12 (PR 76, 82567f8); its handover and the owner decisions D-24..D-26 are on branch docs/owner-decisions-2026-12-02. Start on develop; check with gh pr list that this PR is merged; if still open, finish it with the merge-pr skill first (independent QA on its head). Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits, three required checks, strict).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (dotnet test of tests/MessagingApp.Tests in Debug, recorded 232 passed / 12 skipped).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md and HANDOFF.md section 2 (gh, git push, podman-compose only as the first word of a command; gh without pipes or heredocs; verifier cannot run gh or podman). Masked hidden files (.env.example, .bashrc, .idea) are not edits. Release builds need SIXLABORS_LICENSE_KEY, which agents never have: build and test in Debug locally; Release evidence comes from CI.

GOAL
1. Gate G1 (docs/modernization/ROADMAP.md): collect evidence on develop for each G1 criterion (backend build and 232+ tests, lint, type-check, web build, zero High/Critical in NuGet and npm production trees, full E2E green in CI) from a fresh CI run on develop and the local verify skill (Debug locally; Release from CI). Record it in progress.json and docs/modernization/RISK_DECISION_LOG.md as a G1 request; independent QA (verifier agent, qa-review skill) -> PR into develop -> merge-pr -> merge record. The owner approved G1 in advance (D-24) if every criterion holds; record the approval, or report any failed criterion to the owner.
2. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record.
3. D-25: check Dependabot PRs 59-68 against develop; close those already covered (PR 60 by PR 76), turn any still-needed bump into a lockfile-only task into develop; never merge into main.
4. D-26: add VERIFY-DEBUG-FALLBACK to .claude/skills/verify/SKILL.md (skill text only; never hooks, settings or sandbox). If the sandbox refuses the write, give the owner the exact command.

OPEN OWNER DECISIONS
- None open: D-07 accepted, D-24 G1 pre-approval, D-25 Dependabot delegated, D-26 skill text edits (docs/modernization/RISK_DECISION_LOG.md).

GUARDRAILS
- Gate G0 approved; Phase 1 tasks only until G1. No product code, no bulk dependency upgrade, no schema change. Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; never read SIXLABORS_LICENSE_KEY. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval; Dependabot PRs only per D-25.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md). Hand over in the same turn if no task can proceed.

DONE WHEN
G1 evidence and approval (D-24) are recorded with an independent QA accept and merged with merge-pr, D-25 and D-26 are done or reported, and progress.json reflects evidence and the next task.
