/goal Continue the Social-development modernization as session 9. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only as needed.
2. Run git status / branch / log. Session 8 recorded Gate G1 evidence and its approval under D-24 (D-27), closed Dependabot PRs 59-68 (D-28) and added the verify skill Debug fallback. PR 80 merged them (merge commit 6472b8b); its merge record came in its own PR (check with gh pr list that it is merged). Start on develop. Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits, three required checks, strict).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (dotnet test of tests/MessagingApp.Tests in Debug, recorded 232 passed / 12 skipped).
4. New device: first follow docs/runbooks/NEW_DEVICE_SETUP.md (fresh clone of develop; .env and gh login are recreated by the owner). Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md and HANDOFF.md section 2 (gh, git push, podman-compose only as the first word of a command; gh without pipes, redirects or heredocs; verifier cannot run gh or podman). Masked hidden files (.env.example, .bashrc, .idea) are not edits. Release builds need SIXLABORS_LICENSE_KEY, which agents never have: follow the verify skill (Debug locally; Release evidence from CI).

GOAL
1. T2.1 (docs/modernization/ROADMAP.md Phase 2): read the .NET 9 and .NET 10 breaking-change lists (ASP.NET Core, EF Core, runtime) that apply to this codebase, spike a net10.0 build on a topic branch without merging product code, and write the list of required code edits with file references as the T2.2 input in a new document under docs/modernization/. Record evidence in progress.json; independent QA (verifier agent, qa-review skill) -> PR into develop (document only) -> merge-pr -> merge record.
2. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record.

OPEN OWNER DECISIONS
- None open (docs/modernization/RISK_DECISION_LOG.md up to D-28).

GUARDRAILS
- Gates G0 and G1 approved; Phase 2 tasks only until G2. No feature work, no bulk dependency upgrade, no schema change; the T2.1 spike branch is not merged. Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; never read SIXLABORS_LICENSE_KEY. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md). Hand over in the same turn if no task can proceed.

DONE WHEN
The T2.1 breaking-change list and required code edits are recorded with an independent QA accept and merged with merge-pr, and progress.json reflects evidence and the next task (T2.2).
