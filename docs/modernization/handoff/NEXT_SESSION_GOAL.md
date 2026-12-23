Continue the Social-development modernization as session 28. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2 and its section 3 (working notes). Open other files only when a step needs them, by line range. Do not load docs/history/.
2. Branch fix/t3-8-public-user-dtos (from develop 35ebac9, pushed, no PR yet) holds the session 27 merge record and a wider tolerance in tests/MessagingApp.Tests/AttemptCounterTests.cs (include it in the QA). Never reset, clean or overwrite.
3. Verify the record before new work: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, that 35ebac9 (PR 120) is in develop, and one recorded check: dotnet test in Debug (490 passed / 23 skipped recorded).
4. Sandbox variants of the commands: docs/runbooks/LOCAL_VERIFICATION.md. gh and git push only as the first word of a one-line command. Bash cannot write .claude/.

GOAL
1. T3.8: public and private user DTOs, exact-match search (F-09; docs/DEVELOPMENT_PLAN.md S5). The plan in progress.json currentTask is a draft: complete it before the first change, and split it if the budget check asks for it.
2. When T3.8 is merged, mark F-09 in docs/modernization/AUDIT_FINDINGS.md and take the next row of docs/modernization/ROADMAP.md as nextTask.
3. Each part: failing test first, change, verify skill, independent QA, PR into develop, merge-pr. This changes a public contract and personal data: keep the full checks.
4. Start another task only if the budget check allows it; otherwise hand over.

OPEN OWNER DECISIONS
- T3.8: may email and phone be removed from the responses about other users (not additive), or must the fields stay and be empty? Ask before the change.
- K-17 (media volume or S3) before the first .NET 10 deployment.
- Audit phase 4 (warning hook): decide after the effect of phases 1 to 3 is measured.
- Backlog order: SCHEDULED-POST-AFTER-BAN, PENDING-LEGACY-ROWS, BANNED-LEGACY-ROWS, CHANNEL-MEMBER-UNSUBSCRIBE, SESSION-USER-MISMATCH, NPM-SEMVER-2026-12, HUB-ERRORS-IN-WEB, REVOKE-OLD-FAMILY-ON-LOGIN.

GUARDRAILS
- Gate G2 is approved; Phase 3 work is allowed. Change public contracts only additively (docs/modernization/FEATURE_MAP_AND_CONTRACTS.md); removing an endpoint needs the owner.
- Do not loosen hooks, permissions or the sandbox. No destructive commands, no secret values, never read SIXLABORS_LICENSE_KEY.
- Never claim an unrun check passed. No emoji. No issues, comments or PRs into main without the owner's approval.

HANDOVER
Read context use at the points named in .claude/skills/handover/SKILL.md and do its budget check before a task loop. At 250K finish the current task loop and hand over; at 300K start nothing new; by 400K the handover is complete.

DONE WHEN
The pull request for T3.8 (or its first part, if split) is merged into develop with an independent QA accept and green CI, and progress.json names the next task.
Or: the unfinished state is committed and pushed, check_handover.py exits 0, and the last handoffHistory entry in progress.json is from session 28.
