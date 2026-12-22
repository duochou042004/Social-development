Continue the Social-development modernization as session 23. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2, and sections 5.2, 8 and 9 of docs/harness/CONTEXT_HANDOFF_AUDIT.md. Open other files only when a step needs them, by line range.
2. Branch chore/context-handoff-records (from develop bdff240, pushed, no PR yet) holds only the session 22 merge record. Never reset, clean or overwrite.
3. Verify the record before new work: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, that bdff240 (phase 2, PR 114) is in develop, and python3 -I .claude/skills/handover/scripts/test_check_handover.py (28/28 recorded).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md (dotnet needs the fresh-device prefix). gh and git push only as the first word of a one-line command. Masked hidden files (.env.example, .bashrc) are not edits. Bash cannot write .claude/.

GOAL
1. CONTEXT-HANDOFF phase 3 (records): move closed evidence out of progress.json and the session log out of HANDOFF.md into docs/history/, as audit section 5.2 says. The acceptance criteria, with the five corrections left by the phase 2 review, are in progress.json currentTask. Check first which scripts, skills and documents read the moved parts. Plan, change, verify skill, independent QA, PR into develop, merge-pr.
   Move, never delete: a script must show that the archived JSON equals the original values. Changes to check_handover.py or its test are written outside .claude/ and applied by the owner before QA (D-26, D-37).
2. Then hand over. T3.6 (docs/modernization/ROADMAP.md) is the next session; split it if one loop does not fit the budget.

OPEN OWNER DECISIONS
- K-17 (media volume or S3) before the first .NET 10 deployment.
- Audit phase 4 (warning hook): decide after the effect of phases 1 to 3 is measured.
- Backlog order: SCHEDULED-POST-AFTER-BAN, PENDING-LEGACY-ROWS, BANNED-LEGACY-ROWS, CHANNEL-MEMBER-UNSUBSCRIBE, SESSION-USER-MISMATCH.

GUARDRAILS
- Only phase 3 is approved now. Keep the thresholds. Do not loosen hooks, permissions or the sandbox.
- No product code in this task. No destructive commands, no secret values, never read SIXLABORS_LICENSE_KEY.
- Never claim an unrun check passed. No emoji. No issues, comments or PRs into main without the owner's approval.

HANDOVER
Read context use at the points named in .claude/skills/handover/SKILL.md and do its budget check before a task loop. At 250K finish the current task loop and hand over; at 300K start nothing new; by 400K the handover is complete.

DONE WHEN
The phase 3 pull request is merged into develop with an independent QA accept and green CI, and progress.json nextTask names T3.6.
Or: the unfinished state is committed and pushed, check_handover.py exits 0, and the last handoffHistory entry in progress.json is from session 23.
