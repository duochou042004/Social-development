Continue the Social-development modernization as session 26. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2 and its section 3 (working notes). Open other files only when a step needs them, by line range. Do not load docs/history/.
2. Branch fix/t3-6-redis-ip-limits (from develop d435713, pushed, no PR yet) holds only the session 25 merge record. Never reset, clean or overwrite.
3. Verify the record before new work: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, that d435713 (PR 118) is in develop, and one recorded check: dotnet test in Debug (453 passed / 17 skipped recorded).
4. Sandbox variants of the commands: docs/runbooks/LOCAL_VERIFICATION.md. gh and git push only as the first word of a one-line command. Bash cannot write .claude/.

GOAL
1. T3.6 part (c): Redis-backed IP limits replacing AspNetCoreRateLimit (F-19). The plan in progress.json currentTask is a draft: complete it before the first change. Reuse the IAttemptCounter service of part (a); src/MessagingApp.Api/Hubs/HubGuardFilter.cs shows its use.
2. When part (c) is merged, T3.6 is done: mark F-03 and F-19 in docs/modernization/AUDIT_FINDINGS.md and take the next row of docs/modernization/ROADMAP.md as nextTask.
3. Each part: failing test first, change, verify skill, independent QA, PR into develop, merge-pr. These are authentication and realtime changes: keep the full checks.
4. Start another task only if the budget check allows it; otherwise hand over.

OPEN OWNER DECISIONS
- D-41: the hub limits and input limits of part (b), including the refusal of messages over 5000 characters.
- K-17 (media volume or S3) before the first .NET 10 deployment.
- Audit phase 4 (warning hook): decide after the effect of phases 1 to 3 is measured.
- Backlog order: SCHEDULED-POST-AFTER-BAN, PENDING-LEGACY-ROWS, BANNED-LEGACY-ROWS, CHANNEL-MEMBER-UNSUBSCRIBE, SESSION-USER-MISMATCH, NPM-SEMVER-2026-12, HUB-ERRORS-IN-WEB.

GUARDRAILS
- Gate G2 is approved; Phase 3 work is allowed. Change public contracts only additively (docs/modernization/FEATURE_MAP_AND_CONTRACTS.md); removing an endpoint needs the owner.
- Do not loosen hooks, permissions or the sandbox. No destructive commands, no secret values, never read SIXLABORS_LICENSE_KEY.
- Never claim an unrun check passed. No emoji. No issues, comments or PRs into main without the owner's approval.

HANDOVER
Read context use at the points named in .claude/skills/handover/SKILL.md and do its budget check before a task loop. At 250K finish the current task loop and hand over; at 300K start nothing new; by 400K the handover is complete.

DONE WHEN
The pull request for T3.6 part (c) is merged into develop with an independent QA accept and green CI, and progress.json names the next task.
Or: the unfinished state is committed and pushed, check_handover.py exits 0, and the last handoffHistory entry in progress.json is from session 26.
