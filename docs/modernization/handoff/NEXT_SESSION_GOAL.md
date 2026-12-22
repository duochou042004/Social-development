/goal Continue the Social-development modernization as session 18. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. On another device do docs/runbooks/NEW_DEVICE_SETUP.md first.
2. Run git status / branch / log. Session 17 merged PR 106 and T3.4 (PR 107, 7282912) and wrote this handover in the PR from chore/record-pr-107-merge (check with gh pr list that it is merged). Start on develop, updated with git pull --ff-only. Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected by ruleset 28564515 (PR, merge commits, three required checks, strict).
3. Verify the handover record first (docs/harness/README.md section 4): python3 -I .claude/skills/handover/scripts/check_handover.py, git status matches progress.json, spot re-run dotnet test of tests/MessagingApp.Tests in Debug with -m:1 -p:EnableSourceControlManagerQueries=false (recorded 353 passed / 15 skipped locally; CI 368 / 5 because the two-node tests need Redis).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md (dotnet needs DOTNET_CLI_HOME and XDG_RUNTIME_DIR under $TMPDIR) and HANDOFF.md section 2 (gh only as the first word of a one-line command, without pipes, redirects or heredocs, PR text with --body-file; the verifier cannot run gh; containers are unreachable from sandboxed commands). Masked hidden files (.env.example, .bashrc, .idea) are not edits. Release builds need SIXLABORS_LICENSE_KEY, which agents never have: follow the verify skill (Debug locally; Release evidence from CI). Keep mixed CRLF/LF files byte-identical outside the edit.

GOAL
1. T3.5 (docs/modernization/ROADMAP.md, F-07 in docs/modernization/AUDIT_FINDINGS.md, S3 in docs/DEVELOPMENT_PLAN.md, docs/adr/0003-message-send-acknowledgement-and-idempotency.md): acknowledged idempotent send, client queue and reconnect. Effort L: plan first and split into PRs (server, then client) if needed. Tests first (un-skip the two F-07 tests), smallest change, verify skill in Debug, independent QA, PR into develop, merge-pr, merge record.
2. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record.

OPEN OWNER DECISIONS
- T3.5: ADR-0003 adds a unique partial MongoDB index on existing data; ask how and when to create it before that part.
- K-17 (media volume or S3) before the first .NET 10 deployment; not blocking.
- Backlog CHANNEL-BAN-SUBSCRIPTION (a banned channel subscriber can still read), SCHEDULED-POST-AFTER-BAN and PENDING-LEGACY-ROWS: the owner may order them first; without an answer continue with T3.5.

GUARDRAILS
- Gates G0, G1 and G2 approved; Phase 3 tasks only until G3. No feature work, no schema or index change without the owner, one concern per PR (SWASHBUCKLE-10, xunit v3 and Test SDK 18 are separate). Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; never read SIXLABORS_LICENSE_KEY. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md). Hand over in the same turn if no task can proceed.

DONE WHEN
T3.5 is merged with merge-pr after an independent QA accept and green CI, and progress.json names the next task.
