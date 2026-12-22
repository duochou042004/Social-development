Continue the Social-development modernization as session 22. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2, and sections 4.1, 5.3, 6, 7, 8 and 10 of docs/harness/CONTEXT_HANDOFF_AUDIT.md. Open other files only when a step needs them, by line range.
2. Branch chore/context-handoff-validators (from develop 1f9230f, pushed, no PR yet) holds only the session 21 merge record. Never reset, clean or overwrite.
3. Verify the record before new work: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, that 1f9230f (phase 1, PR 113) is in develop, and python3 -I .claude/hooks/test_handover_stop_check.py (21/21 recorded).
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md. gh and git push only as the first word of a one-line command. Masked hidden files (.env.example, .bashrc) are not edits. Bash cannot write .claude/.

GOAL
1. CONTEXT-HANDOFF phase 2 (validators): the checks of audit section 5.3 with the two corrections of section 10. The acceptance criteria and two small text fixes left by the phase 1 review are in progress.json currentTask. Plan, change, verify skill, independent QA, PR into develop, merge-pr.
   Phase 2 changes a script under .claude/ (D-26, D-37): write the new check_handover.py and its test outside .claude/, let the owner review and apply them, and run the test on the applied copy before QA. Do not write the script into .claude/ yourself.
   Phase 2 also adds the two text rules of audit section 6 to the skills (D-38): readings at phase boundaries and the budget check before a loop.
2. Then hand over. Phase 3 (records) is the next session; T3.6 (docs/modernization/ROADMAP.md) follows it.

OPEN OWNER DECISIONS
- K-17 (media volume or S3) before the first .NET 10 deployment.
- Backlog order: SCHEDULED-POST-AFTER-BAN, PENDING-LEGACY-ROWS, BANNED-LEGACY-ROWS, CHANNEL-MEMBER-UNSUBSCRIBE, SESSION-USER-MISMATCH.

GUARDRAILS
- Only phases 1 to 3 and the two rules of D-38 are approved; the warning hook is not. Keep the thresholds. Do not loosen hooks, permissions or the sandbox.
- No product code in this task. No destructive commands, no secret values, never read SIXLABORS_LICENSE_KEY.
- Never claim an unrun check passed. No emoji. No issues, comments or PRs into main without the owner's approval.

HANDOVER
Call get_usage before each phase, before QA and after each merge. At 250K finish the current task loop and hand over; at 300K start nothing new; by 400K the handover is complete (.claude/skills/handover/SKILL.md).

DONE WHEN
The phase 2 pull request is merged into develop with an independent QA accept and green CI, and progress.json nextTask names the next phase.
Or: the unfinished state is committed and pushed, check_handover.py exits 0, and the last handoffHistory entry in progress.json is from session 22.
