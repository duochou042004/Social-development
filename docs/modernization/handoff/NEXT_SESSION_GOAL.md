Continue the Social-development modernization as session 25. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2 and its section 3 (working notes). Open other files only when a step needs them, by line range. Do not load docs/history/.
2. Branch fix/t3-6-remove-verify-otp (from develop 44a6d77, pushed, no PR yet) holds only the session 24 merge record. Never reset, clean or overwrite.
3. Verify the record before new work: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, that 44a6d77 (PR 116) is in develop, and one recorded check: dotnet test in Debug (404 passed / 18 skipped recorded).
4. Sandbox variants of the commands: docs/runbooks/LOCAL_VERIFICATION.md. gh and git push only as the first word of a one-line command. Bash cannot write .claude/.

GOAL
1. T3.6 part (d): remove POST /api/auth/verify-otp (F-26; owner decision D-40 in docs/modernization/RISK_DECISION_LOG.md). Plan and acceptance criteria are in progress.json currentTask; they include one follow-up of the part (a) review: invalidate the OTP when the email sender throws.
2. Then, one part per loop: (b) hub rate-limit filter and hub input validation (F-13), (c) Redis-backed limits replacing AspNetCoreRateLimit (F-19). Write the plan of a part in currentTask before its first change. IAttemptCounter in src/MessagingApp.Api/Services/AttemptCounter.cs is there for reuse.
3. Each part: failing test first, change, verify skill, independent QA, PR into develop, merge-pr. These are authentication and realtime changes: keep the full checks.
4. Start another part only if the budget check allows it; otherwise hand over.

OPEN OWNER DECISIONS
- D-39: confirm 5 attempts per code, the 60 s cooldown and the accepted residual.
- K-17 (media volume or S3) before the first .NET 10 deployment.
- Audit phase 4 (warning hook): decide after the effect of phases 1 to 3 is measured.
- Backlog order: SCHEDULED-POST-AFTER-BAN, PENDING-LEGACY-ROWS, BANNED-LEGACY-ROWS, CHANNEL-MEMBER-UNSUBSCRIBE, SESSION-USER-MISMATCH, NPM-SEMVER-2026-12.

GUARDRAILS
- Gate G2 is approved; Phase 3 work is allowed. Change public contracts only additively (docs/modernization/FEATURE_MAP_AND_CONTRACTS.md); removing an endpoint needs the owner (given for verify-otp only, D-40).
- Do not loosen hooks, permissions or the sandbox. No destructive commands, no secret values, never read SIXLABORS_LICENSE_KEY.
- Never claim an unrun check passed. No emoji. No issues, comments or PRs into main without the owner's approval.

HANDOVER
Read context use at the points named in .claude/skills/handover/SKILL.md and do its budget check before a task loop. At 250K finish the current task loop and hand over; at 300K start nothing new; by 400K the handover is complete.

DONE WHEN
The pull request for T3.6 part (d) is merged into develop with an independent QA accept and green CI, and progress.json names the next part.
Or: the unfinished state is committed and pushed, check_handover.py exits 0, and the last handoffHistory entry in progress.json is from session 25.
