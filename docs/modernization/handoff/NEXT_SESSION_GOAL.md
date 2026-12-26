Continue the Social-development modernization as session 35. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2 and its section 3 (working notes). Open other files only when a step needs them, by line range. Do not load docs/history/.
2. Branch fix/user-search-polish (from develop 433ba74, pushed, no PR yet) holds only the session 34 merge record. Never reset, clean or overwrite.
3. Verify the record before new work: python3 -I .claude/skills/handover/scripts/check_handover.py, git status, that 433ba74 (PR 130) is in develop, and one recorded check: dotnet test in Debug (551 passed / 23 skipped recorded).
4. Sandbox variants of the commands: docs/runbooks/LOCAL_VERIFICATION.md. gh and git push only as the first word of a one-line command. Bash cannot write .claude/.

GOAL
1. USER-SEARCH-POLISH (D-48): a display name searched with spaces around it finds nothing, and the one-to-one chat header renders an empty <p>. The plan in progress.json currentTask is a draft: complete it before the first change.
2. Then NPM-SEMVER-2026-12 (D-48): the semver advisory in the development packages of web/. Then close both backlog items; REJOIN-AFTER-REJECT becomes nextTask.
3. Each task: failing test first, change, verify skill, independent QA, PR into develop, merge-pr.
4. Start another task only if the budget check allows it; otherwise hand over.

OPEN OWNER DECISIONS
- None now. Deployment items (media storage, row count, trusted proxies) wait in docs/runbooks/RELEASE_AND_ROLLBACK.md until a deployment is planned (D-59); do not raise them each session.
- The backlog order is decided: D-48 in docs/modernization/RISK_DECISION_LOG.md. Roadmap tasks and this order replace asking again.

GUARDRAILS
- Gate G2 is approved; Phase 3 work is allowed. Change public contracts only additively (docs/modernization/FEATURE_MAP_AND_CONTRACTS.md); removing an endpoint needs the owner.
- Do not loosen hooks, permissions or the sandbox. No destructive commands, no secret values, never read SIXLABORS_LICENSE_KEY.
- Never claim an unrun check passed. No emoji. No issues, comments or PRs into main without the owner's approval.

HANDOVER
Read context use at the points named in .claude/skills/handover/SKILL.md and do its budget check before a task loop. At 250K finish the current task loop and hand over; at 300K start nothing new; by 400K the handover is complete.

DONE WHEN
The pull requests for USER-SEARCH-POLISH and NPM-SEMVER-2026-12 are merged into develop, each with an independent QA accept and green CI, and every item under BEFORE THE DEVICE SWITCH is met.
Or, only if a blocker outside the session or the 300K limit stops the work: the final report names the blocker and each unfinished task, everything is pushed, and check_handover.py exits 0.

BEFORE THE DEVICE SWITCH
The owner changes devices after this session. A handover alone does not finish it: complete A, then B.
A. Work, in this order
1. USER-SEARCH-POLISH: all acceptance criteria met, merged.
2. NPM-SEMVER-2026-12: the same.
3. No open pull request or half-done change of this session is left.
B. Safe handover, only after A
1. Everything is pushed; the remote branch head equals HEAD.
2. fix/t3-4-read-receipts has 2 commits only on this device (recorded as superseded). Check that against develop, then ask the owner: push or let go. Never delete it.
3. Update docs/runbooks/NEW_DEVICE_SETUP.md (old: test counts, the branch to check out).
4. Run the handover skill; the new prompt starts with a fresh clone, that runbook and the branch.
5. Point the owner to section 2 of that runbook: what to recreate by hand. Never print values.
