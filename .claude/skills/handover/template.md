/goal Continue the Social-development modernization as session <N>. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only when a task needs them.
2. Run git status / branch / log. Branch <branch> (from <base>@<sha>). <Commit state: what is committed, what is uncommitted and listed in progress.json branch.uncommitted>. Do not reset, clean, stash-drop or overwrite it. Commit and push topic branches per D-19 (docs/git-governance.md).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check.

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
Watch context use. At 300K tokens stop starting new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md).

DONE WHEN
<Acceptance criteria by task ID, pointing at the spec file; progress.json reflects evidence and the next task.>
