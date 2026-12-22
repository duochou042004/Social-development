/goal Continue the Social-development modernization as session 21. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read AGENTS.md, then with jq only phase, branch, currentTask, blockers, nextTask, handoff and context from progress.json (228 KB; never print it whole), sections 1 and the last session entries of 2 in docs/modernization/HANDOFF.md, and docs/modernization/README.md. Read source by line range, in small commands. On another device do docs/runbooks/NEW_DEVICE_SETUP.md first.
2. Run git status / branch / log. Work continues on branch fix/t3-6-rate-limits (pushed, handover records only, no PR yet; base develop 4622a74). Never reset, clean or overwrite. Commit and push topic branches per D-19 (docs/git-governance.md); git push origin <branch> as the first word of its own command. develop and main are protected (ruleset 28564515).
3. Verify the handover record first (docs/harness/README.md section 4): python3 -I .claude/skills/handover/scripts/check_handover.py, git status matches progress.json, spot re-run dotnet test of tests/MessagingApp.Tests in Debug with -m:1 -p:EnableSourceControlManagerQueries=false (recorded 375 passed / 16 skipped; CI runs more with Redis and MongoDB).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md (dotnet needs DOTNET_CLI_HOME and XDG_RUNTIME_DIR under $TMPDIR) and HANDOFF.md section 2 (gh only as the first word of a one-line command, without pipes, redirects or heredocs, PR text with --body-file; the verifier cannot run gh; containers are unreachable from sandboxed commands). Masked hidden files (.env.example, .bashrc, .idea) are not edits. Release builds need SIXLABORS_LICENSE_KEY, which agents never have: follow the verify skill (Debug locally; Release evidence from CI). Keep CRLF/LF as they are.

GOAL
1. T3.6 (docs/modernization/ROADMAP.md; findings F-03, F-13, F-19, F-26 in docs/modernization/AUDIT_FINDINGS.md): OTP attempt budget, Redis-backed limits, trusted proxy IP, hub rate-limit filter, replace AspNetCoreRateLimit, decide verify-otp.
   a. Split it into one PR per concern; write the split, plan and acceptance criteria in progress.json currentTask. Start with F-03 (OTP attempts), failing test first.
   b. Per PR: update FEATURE_MAP_AND_CONTRACTS.md and AUDIT_FINDINGS.md where behavior changes, verify skill plus npm test, push and read CI, independent QA, PR, merge-pr.
2. D-21: the Stop hook (.claude/hooks/handover_stop_check.py) checks that GOAL names progress.json nextTask.id and branch.working exists. Keep both current in every merge record.

OPEN OWNER DECISIONS
- K-17 (media volume or S3) before the first .NET 10 deployment; not blocking.
- Backlog RECORDS-SIZE (move closed evidence out of progress.json): proposed, not approved.
- Backlog SCHEDULED-POST-AFTER-BAN, PENDING-LEGACY-ROWS, BANNED-LEGACY-ROWS, CHANNEL-MEMBER-UNSUBSCRIBE and SESSION-USER-MISMATCH: order not decided.

GUARDRAILS
- Gates G0, G1 and G2 approved; Phase 3 tasks only until G3. No feature work, no schema or index change without the owner, one concern per PR (SWASHBUCKLE-10, xunit v3 and Test SDK 18 are separate). Preserve contracts in docs/modernization/FEATURE_MAP_AND_CONTRACTS.md.
- No destructive DB/migration/volume commands. Never print secret values; never read SIXLABORS_LICENSE_KEY. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Call get_usage after every merge and record context.tokensUsed. At 250K finish the current task loop and hand over; at 300K start no new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md).

DONE WHEN
The first T3.6 pull request is merged with merge-pr after an independent QA accept and green CI, and progress.json names the next task.
