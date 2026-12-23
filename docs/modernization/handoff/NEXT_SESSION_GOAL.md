Continue the Social-development modernization as session 31. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2 and its section 3 (working notes). Open other files only when a step needs them, by line range. Do not load docs/history/.
2. Branch fix/t3-10-forward-reactions (from develop 2c5ed4e, pushed, no PR yet) holds only the session 30 merge record. Never reset, clean or overwrite.
3. Verify the record before new work: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, that 2c5ed4e (PR 124) is in develop, and one recorded check: dotnet test in Debug (511 passed / 23 skipped recorded).
4. Sandbox variants of the commands: docs/runbooks/LOCAL_VERIFICATION.md. gh and git push only as the first word of a one-line command. Bash cannot write .claude/.

GOAL
1. T3.10 together with HUB-ERRORS-IN-WEB: one forward command behind all forward paths (F-14), atomic reactions (F-15), and a refused hub command is visible in the web client. The plan in progress.json currentTask is a draft: complete it before the first change, and split it if the budget check asks for it.
2. When it is merged, close the backlog item, update the findings in the docs, and take the next item of D-48 as nextTask.
3. Each task: failing test first, change, verify skill, independent QA, PR into develop, merge-pr. This changes realtime delivery and data: keep the full checks.
4. Start another task only if the budget check allows it; otherwise hand over.

OPEN OWNER DECISIONS
- F-17: should channel posts send push notifications to subscribers? Do not build it before the owner confirms.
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
The pull request for T3.10 (or its first part) is merged into develop with an independent QA accept and green CI, and progress.json names the next task.
Or: the unfinished state is committed and pushed, check_handover.py exits 0, and the last handoffHistory entry in progress.json is from session 31.
