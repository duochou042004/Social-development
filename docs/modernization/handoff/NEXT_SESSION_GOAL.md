Continue the Social-development modernization as session 36, on a new device. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. This is a fresh clone, probably on develop, whose records are older. First run git fetch origin and git switch fix/removed-member-subscription yourself; do not ask the owner to do it. Then read docs/runbooks/NEW_DEVICE_SETUP.md and do its section 4. Section 2 is the owner's part (.env, gh login, git identity): if something there is missing, ask the owner; never ask for or print a value. Check the tools of section 3.
2. Branch fix/removed-member-subscription (from develop 87a0bc9, pushed, no PR yet) holds only the session 35 merge record and handover. Never reset, clean or overwrite.
3. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2 and its section 3 (working notes). Open other files only when a step needs them, by line range. Do not load docs/history/.
4. Verify the record before new work: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, that 87a0bc9 (PR 133) is in develop, and one recorded check: dotnet test in Debug (557 passed / 24 skipped recorded).
5. Sandbox variants of the commands: docs/runbooks/LOCAL_VERIFICATION.md. gh and git push only as the first word of a one-line command. Bash cannot write .claude/.
6. Correct the device notes in HANDOFF.md section 3 (tool versions, what the sandbox blocks) for the new device.

GOAL
1. REMOVED-MEMBER-SUBSCRIPTION: a channel member who is removed or leaves keeps the subscription row, which still gives read access (from code reading; confirm it with a test). The plan in progress.json currentTask is a draft: complete it before the first change.
2. Failing test first, change, verify skill, independent QA, PR into develop, merge-pr.
3. Then propose an order for the rest of the backlog in progress.json (D-48 is finished), record it as a decision, and start the next task only if the budget check allows it; otherwise hand over.

OPEN OWNER DECISIONS
- None now. Deployment items wait in docs/runbooks/RELEASE_AND_ROLLBACK.md until a deployment is planned (D-59); do not raise them each session.

GUARDRAILS
- Gate G2 is approved; Phase 3 work is allowed. Change public contracts only additively (docs/modernization/FEATURE_MAP_AND_CONTRACTS.md); removing an endpoint needs the owner.
- Do not loosen hooks, permissions or the sandbox. No destructive commands, no secret values, never read SIXLABORS_LICENSE_KEY.
- Never claim an unrun check passed. No emoji. No issues, comments or PRs into main without the owner's approval.

HANDOVER
Read context use at the points named in .claude/skills/handover/SKILL.md and do its budget check before a task loop. At 250K finish the current task loop and hand over; at 300K start nothing new; by 400K the handover is complete.

DONE WHEN
The pull request for REMOVED-MEMBER-SUBSCRIPTION is merged into develop with an independent QA accept and green CI, and progress.json nextTask names another task.
Or: the unfinished state is committed and pushed, check_handover.py exits 0, and the last handoffHistory entry in progress.json is from session 36.
