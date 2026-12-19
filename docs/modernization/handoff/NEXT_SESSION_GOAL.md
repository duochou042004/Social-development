/goal Continue the Social-development modernization as session 12. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only as needed.
2. Run git status / branch / log. Session 11 did T2.4 (test packages), merged as PR 90 (merge commit badaa07); its merge record came in its own PR (check with gh pr list that it is merged). Start on develop. Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits, three required checks, strict).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check (dotnet test of tests/MessagingApp.Tests in Debug, recorded 242 passed / 12 skipped on net10.0; the VSTEST_ARTIFACTS_DIRECTORY notice is a sandbox effect, see the runbook row).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md (on this device dotnet needs DOTNET_CLI_HOME and XDG_RUNTIME_DIR under $TMPDIR) and HANDOFF.md section 2 (gh and git push only as the first word of a command; gh without pipes, redirects or heredocs; the verifier cannot run gh; the sandbox cannot reach the Docker socket). Masked hidden files (.env.example, .bashrc, .idea) are not edits. Release builds need SIXLABORS_LICENSE_KEY, which agents never have: follow the verify skill (Debug locally; Release evidence from CI).

GOAL
1. G2 (docs/modernization/ROADMAP.md Gate G2; progress.json nextTask): collect Gate G2 evidence on develop. CI run 50493115321 (Release, E2E) plus a local Debug verify cover the G1 checks on .NET 10. The container build and start (non-root aspnet:10.0, writable App_Data), the Compose smoke (register 3 users, 1:1 chat, group, channel, media upload) and the rollback rehearsal need Docker outside the sandbox and the Six Labors key as a build secret, which agents never handle: first ask the owner to run them (or to allow docker outside the sandbox) and record the results they report. Record the evidence in progress.json, independent QA (verifier, qa-review skill), PR into develop, merge-pr, merge record. The owner approves G2.
2. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record.

OPEN OWNER DECISIONS
- How the G2 container build, Compose smoke and rollback rehearsal are run (owner outside the sandbox, or docker allowed for agents) and G2 approval.

GUARDRAILS
- Gates G0 and G1 approved; Phase 2 work and G2 evidence only until G2 is approved. No feature work, no schema change, one concern per PR (SWASHBUCKLE-10, xunit v3 and Test SDK 18 are separate). Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; never read SIXLABORS_LICENSE_KEY. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md). Hand over in the same turn if no task can proceed.

DONE WHEN
G2 evidence is recorded in progress.json (CI run IDs, local verify, owner-reported container and Compose smoke results or "not-run" with reason), reviewed by independent QA and merged with merge-pr; the owner has been asked to approve G2; nextTask names the next task (Phase 3, T3.x, only after G2 approval).
