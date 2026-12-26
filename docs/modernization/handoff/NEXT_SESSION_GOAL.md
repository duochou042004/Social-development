Continue the Social-development modernization as session 35. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2 and its section 3 (working notes). Open other files only when a step needs them, by line range. Do not load docs/history/.
2. Branch fix/user-search-polish (from develop 433ba74, pushed, no PR yet) holds only the session 34 merge record. Never reset, clean or overwrite.
3. Verify the record before new work: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, that 433ba74 (PR 130) is in develop, and one recorded check: dotnet test in Debug (551 passed / 23 skipped recorded).
4. Sandbox variants of the commands: docs/runbooks/LOCAL_VERIFICATION.md. gh and git push only as the first word of a one-line command. Bash cannot write .claude/.

GOAL
1. USER-SEARCH-POLISH (D-48): a display name searched with spaces around it finds nothing, and the one-to-one chat header renders an empty <p>. The plan in progress.json currentTask is a draft: complete it before the first change.
2. When it is merged, close the backlog item and take the next item of D-48 (NPM-SEMVER-2026-12) as nextTask. New since D-48: REJOIN-AFTER-REJECT, CHANNEL-MEMBER-LEAVE.
3. Each task: failing test first, change, verify skill, independent QA, PR into develop, merge-pr.
4. Start another task only if the budget check allows it; otherwise hand over.

OPEN OWNER DECISIONS
- Leftover member rows (D-57): the API ignores them. The owner may run scripts/count_legacy_member_rows.sql (read-only) on real data; cleaning rows needs the owner.
- K-17: S3 is chosen (D-46); the owner picks the service and sets up the bucket before the first .NET 10 deployment.
- Set Deployment__TrustedProxies before deploying behind a TLS proxy (docs/guides/DEPLOYMENT_CONFIGURATION.md).
- The backlog order is decided: D-48 in docs/modernization/RISK_DECISION_LOG.md. Roadmap tasks and this order replace asking again.

GUARDRAILS
- Gate G2 is approved; Phase 3 work is allowed. Change public contracts only additively (docs/modernization/FEATURE_MAP_AND_CONTRACTS.md); removing an endpoint needs the owner.
- Do not loosen hooks, permissions or the sandbox. No destructive commands, no secret values, never read SIXLABORS_LICENSE_KEY.
- Never claim an unrun check passed. No emoji. No issues, comments or PRs into main without the owner's approval.

HANDOVER
Read context use at the points named in .claude/skills/handover/SKILL.md and do its budget check before a task loop. At 250K finish the current task loop and hand over; at 300K start nothing new; by 400K the handover is complete.

DONE WHEN
The pull request for USER-SEARCH-POLISH is merged into develop with an independent QA accept and green CI, and progress.json names the next task.
Or: the unfinished state is committed and pushed, check_handover.py exits 0, and the last handoffHistory entry in progress.json is from session 35.
