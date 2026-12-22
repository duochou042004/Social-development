Continue the Social-development modernization as session 24. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2 and its section 3 (working notes). Open other files only when a step needs them, by line range. Do not load docs/history/.
2. Branch fix/t3-6-abuse-controls (from develop 39a497e, pushed, no PR yet) holds only the session 23 merge record and one sentence in the handover skill. Never reset, clean or overwrite.
3. Verify the record before new work: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, that 39a497e (PR 115) is in develop, and one recorded check: dotnet test in Debug (375 passed / 16 skipped recorded).
4. Sandbox variants of the commands: docs/runbooks/LOCAL_VERIFICATION.md. gh and git push only as the first word of a one-line command. Bash cannot write .claude/.

GOAL
1. T3.6 (docs/modernization/ROADMAP.md row T3.6; docs/modernization/AUDIT_FINDINGS.md F-03, F-13, F-19, F-26): OTP attempt budget, Redis-backed limits, trusted proxy IP, hub rate-limit filter, replacement of AspNetCoreRateLimit, and the verify-otp decision.
   It is too large for one loop. First read the findings and the current code, then write the split and the plan of the first part in progress.json currentTask. A suggested split is there; start with the OTP attempt budget and the trusted proxy IP (F-03).
2. Then one part per loop: failing test first, change, verify skill, independent QA, PR into develop, merge-pr. These are authentication changes: keep the full checks.
3. Start another part only if the budget check allows it; otherwise hand over.

OPEN OWNER DECISIONS
- verify-otp (F-26): remove, or keep and document. Present the options with the T3.6 plan.
- K-17 (media volume or S3) before the first .NET 10 deployment.
- Audit phase 4 (warning hook): decide after the effect of phases 1 to 3 is measured.
- Backlog order: SCHEDULED-POST-AFTER-BAN, PENDING-LEGACY-ROWS, BANNED-LEGACY-ROWS, CHANNEL-MEMBER-UNSUBSCRIBE, SESSION-USER-MISMATCH, NPM-SEMVER-2026-12.

GUARDRAILS
- Gate G2 is approved; Phase 3 work is allowed. Change public contracts only additively (docs/modernization/FEATURE_MAP_AND_CONTRACTS.md); removing an endpoint needs the owner.
- Do not loosen hooks, permissions or the sandbox. No destructive commands, no secret values, never read SIXLABORS_LICENSE_KEY.
- Never claim an unrun check passed. No emoji. No issues, comments or PRs into main without the owner's approval.

HANDOVER
Read context use at the points named in .claude/skills/handover/SKILL.md and do its budget check before a task loop. At 250K finish the current task loop and hand over; at 300K start nothing new; by 400K the handover is complete.

DONE WHEN
The pull request for the first part of T3.6 is merged into develop with an independent QA accept and green CI, and progress.json names the next part.
Or: the unfinished state is committed and pushed, check_handover.py exits 0, and the last handoffHistory entry in progress.json is from session 24.
