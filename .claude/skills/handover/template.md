Continue the Social-development modernization as session <N>. Work only from repository files; there is no chat history. (Owner: paste this as a normal message. To use /goal as well, give it only the text under DONE WHEN.)

START
1. AGENTS.md is loaded already. From progress.json read with jq only phase, branch, currentTask, nextTask, blockers, handoff and context. Read the last session entry in docs/modernization/HANDOFF.md section 2 and <the spec of the task>. Open other files only when a step needs them, by line range.
2. Branch <branch> (from <base>@<sha>). <Commit state: what is committed, what is uncommitted and listed in progress.json branch.uncommitted>. Never reset, clean or overwrite.
3. Verify the record before new work (docs/harness/README.md section 4): python3 -I .claude/skills/handover/scripts/check_handover.py, git status, and one recorded check re-run.

GOAL
<One paragraph: the next task(s) by ID with the spec file for each, in order, each as plan -> implement -> independent QA -> record in progress.json.>

OPEN OWNER DECISIONS
<Bullet list: decision, where it is recorded. Ask the owner; do not decide for them.>

GUARDRAILS
- <Gate status and what it forbids.>
- No destructive DB/migration/volume commands. Never print secret values; report type and location only.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Read context use at the points named in .claude/skills/handover/SKILL.md and do its budget check before a task loop. At 250K finish the current task loop and hand over; at 300K start nothing new; by 400K the handover is complete.

DONE WHEN
<Only results that a command or a pull request can show, by task ID, for example "PR for <task> merged into develop with green CI and an independent QA accept; progress.json nextTask names <task>". No instructions, no reading steps.>
Or: the unfinished state is committed and pushed, check_handover.py exits 0, and the last handoffHistory entry in progress.json is from session <N>.
