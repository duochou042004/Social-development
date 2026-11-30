/goal Continue the Social-development modernization as session 3. Work only from repository files; there is no chat history or memory from earlier sessions.

START
1. Read in order: AGENTS.md, progress.json, docs/modernization/HANDOFF.md, docs/modernization/README.md. Read other docs only when a task needs them.
2. Run git status / branch / log. Branch docs/modernization-assessment (from develop@8c6fe40). Nothing is committed; all session 1-2 work is uncommitted in this checkout and listed in progress.json branch.uncommitted. Do not reset, clean, stash-drop or overwrite it. Commit and push topic branches per D-19 (docs/git-governance.md).
3. Verify the handover record first (docs/harness/README.md section 4): git status matches progress.json, named files exist, spot re-run one recorded check.
4. .claude/settings.json enables a sandbox with GitHub/npm domains only; gh and podman run outside it when they are the first word of a command. If a needed command is blocked, report the restriction; never widen the sandbox yourself. Inside the sandbox, git status lists masked hidden files (.env.example as modified, .bashrc, .idea and similar as untracked); these are sandbox masks, not edits, and the handover checker ignores them.

GOAL
Close the owner decisions left by session 2, then return to Gate G0 and roadmap T1.1:
- H-2 is done; the guard hook is active. Follow docs/git-governance.md: push only to topic branches, no git merge, topic-branch pushes, PRs into develop and Auto-fix need no owner confirmation (D-19); merge verified PRs with the merge-pr skill (.claude/skills/merge-pr/SKILL.md), then clean up and report. Never approve PRs, write RELEASE-APPROVED or print the GitHub token (hook-enforced).
- H-4: apply only what the owner approved from docs/harness/CLAUDE_CODE_SETTINGS.md sections 3-5; delete claude-setting-setup/ only after the owner confirms the settings.
- Then G0 (ADR-0001..0005) and T1.1 per docs/modernization/ROADMAP.md, as the harness pilot.

OPEN OWNER DECISIONS (ask; do not decide)
- Enable branch protection on main and develop with required status checks; optionally disable squash/rebase merges.
- Remaining sandbox widening list and user-tier settings diff (D-10, docs/harness/CLAUDE_CODE_SETTINGS.md; project denies were decided in D-11).
- Confirm settings, then delete claude-setting-setup/.
- F-29/K-12: rotate the Brevo key, review Brevo logs, ask GitHub Support to purge refs/pull/2/head (owner only).
- F-30/K-13: branch protection, Dependabot alerts, secret scanning (owner only).
- Gate G0; whether to commit this branch.

GUARDRAILS
- Gate G0 open: no product-code, dependency, schema, CI or deployment changes.
- No destructive DB/migration/volume commands. Never print secret values; report type and location only. Never fetch the F-29 commit contents.
- Never claim an unrun check passed. No emoji (repository rule).
- No GitHub/GitLab issues, comments, pipelines or PRs into main without explicit owner approval.

HANDOVER
Watch context use. At 300K tokens stop starting new work; by 400K hand over with the handover skill (.claude/skills/handover/SKILL.md), including the checker script.

DONE WHEN
Every open owner decision above is answered and recorded in docs/modernization/RISK_DECISION_LOG.md; approved H-2/H-4 work follows the HoH workflow in AGENTS.md and meets its acceptance in docs/modernization/HANDOFF.md section 3 with independent QA; progress.json reflects evidence and the next task.
