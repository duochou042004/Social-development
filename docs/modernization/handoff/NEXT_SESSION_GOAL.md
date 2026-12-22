Continue the Social-development modernization as session 21. Work only from repository files; there is no chat history. (Owner: paste this as a normal message, not with /goal. The task starts with a discussion, and /goal would judge every line below as a finish condition.)

START
1. AGENTS.md is loaded already. Read docs/harness/CONTEXT_HANDOFF_AUDIT.md in full; it is the spec. From progress.json (230 KB) read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last two session entries in docs/modernization/HANDOFF.md section 2. Open other files only when a step needs them, by line range.
2. Branch chore/context-handoff (pushed, no PR yet; base develop 4622a74) holds the audit and handover records only. Never reset, clean or overwrite.
3. Verify the record: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, and that 4622a74 is in develop. Call get_usage and note the value before and after this section; the audit predicts that orientation gets cheaper.
4. Sandbox notes: docs/runbooks/LOCAL_VERIFICATION.md. gh and git push only as the first word of a one-line command. Masked hidden files (.env.example, .bashrc) are not edits. Bash cannot write .claude/.

GOAL
1. CONTEXT-HANDOFF, step 1: settle the design with the owner before changing anything. Challenge the audit first: it was written by one session and not independently reviewed. Then discuss, one topic at a time with a recommendation:
   a. Is one task loop per session acceptable, given about 88K startup and about 96K orientation?
   b. Which phases of section 8 to approve, and their order.
   c. Who writes and applies hook and script changes (D-26).
   d. The testing rule in section 5.5: which changes count as risky.
   e. Which connectors and plugins this project needs.
   Record the answers in docs/modernization/RISK_DECISION_LOG.md and progress.json.
2. Step 2: implement only the approved phases, one pull request each: plan, change, verify skill, independent QA, PR into develop, merge-pr.
3. Afterwards T3.6 (docs/modernization/ROADMAP.md), on a new branch from develop.

OPEN OWNER DECISIONS
- Audit section 9; K-17 (media volume or S3) before the first .NET 10 deployment.
- Backlog order: SCHEDULED-POST-AFTER-BAN, PENDING-LEGACY-ROWS, BANNED-LEGACY-ROWS, CHANNEL-MEMBER-UNSUBSCRIBE, SESSION-USER-MISMATCH.

GUARDRAILS
- No implementation before the owner approves a phase. Keep the 250K/300K/400K thresholds. Do not loosen hooks, permissions or the sandbox.
- No product code in this task. No destructive commands, no secret values, never read SIXLABORS_LICENSE_KEY.
- Never claim an unrun check passed. No emoji. No issues, comments or PRs into main without the owner's approval.

HANDOVER
Call get_usage before each phase, before QA and after each merge. At 250K finish the current loop and hand over; at 300K start nothing new; by 400K the handover is complete (.claude/skills/handover/SKILL.md).

DONE WHEN
The owner's decisions are recorded, every phase approved for this session is merged with an independent QA accept and green CI, and progress.json names the next task.
