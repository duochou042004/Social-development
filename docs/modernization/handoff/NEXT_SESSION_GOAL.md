Continue the Social-development modernization as session 33. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2 and its section 3 (working notes). Open other files only when a step needs them, by line range. Do not load docs/history/.
2. Branch fix/legacy-member-rows (from develop 1b69523, pushed, no PR yet) holds only the session 32 merge record. Never reset, clean or overwrite.
3. Verify the record before new work: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, that 1b69523 (PR 126) is in develop, and one recorded check: dotnet test in Debug (528 passed / 22 skipped recorded).
4. Sandbox variants of the commands: docs/runbooks/LOCAL_VERIFICATION.md. gh and git push only as the first word of a one-line command. Bash cannot write .claude/.

GOAL
1. BANNED-LEGACY-ROWS with PENDING-LEGACY-ROWS (D-48): conversation rows left next to a banned or pending member row. Start with a read-only count query; no data change without the owner. The plan in progress.json currentTask is a draft: complete it before the first change.
2. When it is merged, close both backlog items, update F-34 and F-35 in the docs, and take the next item of D-48 as nextTask.
3. Each task: failing test first, change, verify skill, independent QA, PR into develop, merge-pr. This touches access and delivery: keep the full checks.
4. Start another task only if the budget check allows it; otherwise hand over.

OPEN OWNER DECISIONS
- BANNED-LEGACY-ROWS: the count needs a database with real data; the owner runs the query or names the database. Cleaning rows needs the owner.
- D-55: should a scheduled post also be refused if its author lost the administrator role or left? Today it is published.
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
The pull request for BANNED-LEGACY-ROWS is merged into develop with an independent QA accept and green CI, and progress.json names the next task.
Or: the unfinished state is committed and pushed, check_handover.py exits 0, and the last handoffHistory entry in progress.json is from session 33.
