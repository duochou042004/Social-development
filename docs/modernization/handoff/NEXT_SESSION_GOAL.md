Continue the Social-development modernization as session 34. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2 and its section 3 (working notes). Open other files only when a step needs them, by line range. Do not load docs/history/.
2. Branch fix/channel-member-unsubscribe (from develop e2beff2, pushed, no PR yet) holds only the session 33 merge record. develop is ahead by PR 128 (axios, 8a5812d): run gh pr update-branch once the PR exists, then npm ci in web/. Never reset, clean or overwrite.
3. Verify the record before new work: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, that e2beff2 (PR 129) is in develop, and one recorded check: dotnet test in Debug (544 passed / 23 skipped recorded).
4. Sandbox variants of the commands: docs/runbooks/LOCAL_VERIFICATION.md. gh and git push only as the first word of a one-line command. Bash cannot write .claude/.

GOAL
1. CHANNEL-MEMBER-UNSUBSCRIBE (D-48): unsubscribing takes the conversation row and the live events away from a user who is also an approved channel member. The plan in progress.json currentTask is a draft: complete it before the first change, with the push rule for such a member.
2. When it is merged, close the backlog item and take the next item of D-48 as nextTask. New since D-48: REJOIN-AFTER-REJECT.
3. Each task: failing test first, change, verify skill, independent QA, PR into develop, merge-pr. This touches access and delivery: keep the full checks.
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
The pull request for CHANNEL-MEMBER-UNSUBSCRIBE is merged into develop with an independent QA accept and green CI, and progress.json names the next task.
Or: the unfinished state is committed and pushed, check_handover.py exits 0, and the last handoffHistory entry in progress.json is from session 34.
