/goal Continue the Social-development modernization as session 20. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. On another device do docs/runbooks/NEW_DEVICE_SETUP.md first.
2. Run git status / branch / log. Work continues on branch fix/t3-5-send-index (pushed, handover records only, no PR yet; base develop 1417afe). Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected (ruleset 28564515).
3. Verify the handover record first (docs/harness/README.md section 4): python3 -I .claude/skills/handover/scripts/check_handover.py, git status matches progress.json, spot re-run dotnet test of tests/MessagingApp.Tests in Debug with -m:1 -p:EnableSourceControlManagerQueries=false (recorded 369 passed / 13 skipped; CI runs more with Redis).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md (dotnet needs DOTNET_CLI_HOME and XDG_RUNTIME_DIR under $TMPDIR) and HANDOFF.md section 2 (gh only as the first word of a one-line command, without pipes, redirects or heredocs, PR text with --body-file; the verifier cannot run gh; containers are unreachable from sandboxed commands). Masked hidden files (.env.example, .bashrc, .idea) are not edits. Release builds need SIXLABORS_LICENSE_KEY, which agents never have: follow the verify skill (Debug locally; Release evidence from CI). Keep CRLF/LF as they are.

GOAL
1. T3.5 (F-07, S3 in docs/DEVELOPMENT_PLAN.md, docs/adr/0003-message-send-acknowledgement-and-idempotency.md; progress.json currentTask). Server and client parts merged (PRs 109, 110). Left: the unique partial index on (senderId, tempId), filter tempId of type string, in its own PR.
   a. If the owner has answered (below): plan, tests first, implement, update FEATURE_MAP_AND_CONTRACTS.md and F-07 in AUDIT_FINDINGS.md, verify skill plus npm test, independent QA, PR, merge-pr.
   b. If not: ask once, then work on CHANNEL-BAN-SUBSCRIPTION (progress.json backlog, D-34): failing test first, same loop. Make it nextTask and name it here.
2. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record.

OPEN OWNER DECISIONS
- T3.5 index, asked 2026-12-22: create the unique partial index (senderId, tempId; tempId of type string) at API startup, logging instead of failing on duplicates (recommended), or by a script in the release? No answer recorded yet.
- K-17 (media volume or S3) before the first .NET 10 deployment; not blocking.
- Backlog SCHEDULED-POST-AFTER-BAN and PENDING-LEGACY-ROWS.

GUARDRAILS
- Gates G0, G1 and G2 approved; Phase 3 tasks only until G3. No feature work, no schema or index change without the owner, one concern per PR (SWASHBUCKLE-10, xunit v3 and Test SDK 18 are separate). Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; never read SIXLABORS_LICENSE_KEY. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md).

DONE WHEN
The T3.5 index part is merged with merge-pr after an independent QA accept and green CI, or it still waits for the owner and CHANNEL-BAN-SUBSCRIPTION is merged the same way; progress.json names the next task.
