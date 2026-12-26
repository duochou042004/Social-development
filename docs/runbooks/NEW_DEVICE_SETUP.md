# Continue Work on a New Device

> Written 2026-12-03 (session 8) when the owner moved development to a new device. The new
> device has no chat history, no Claude Code memory and no copy of the old working tree. The
> repository on GitHub is the complete record (AGENTS.md: "the repository is the record").
>
> Used again 2026-12-19 (session 13): the owner reinstalls Debian on the session 9-13 device.
> At that point `develop` was at the PR 98 merge plus the session 13 record PR, with no unpushed
> branches, no stashes and no open agent pull requests; only `develop`, `main` and `preventive`
> remain on origin. The reinstall is a new device for this runbook: redo section 2 and 3.
>
> Used again 2026-12-26 (session 35): the owner changes devices. `develop` is at the PR 133 merge (`87a0bc9`); the handover record
> is on the pushed branch `fix/removed-member-subscription`. No stashes and no open agent pull requests. One branch exists only on the old
> device, `fix/t3-4-read-receipts`; its two commits are patch-identical to commits of PR 107 in `develop`, so nothing is lost.

## 1. What is already on GitHub (nothing to copy)

- `develop` holds every merged task, the records (`progress.json`,
  `docs/modernization/*`, `docs/modernization/RISK_DECISION_LOG.md`) and the next session's
  prompt `docs/modernization/handoff/NEXT_SESSION_GOAL.md`. After a handover the newest records and prompt are on the
  branch in `progress.json` `branch.working`, which is ahead of `develop`. `main` is unchanged since the initial
  commit. Remote branch `preventive` (left alone, D-16) is not work in progress; the leftover
  `dependabot/*` branches were gone by 2026-12-19.
- Agent configuration is committed in `.claude/`: `settings.json` (sandbox, network allowlist,
  guard and Stop hooks, the owner's `docker *` and `gh *` sandbox exemptions; paths use `~`, so
  they work under any home directory), `agents/`,
  `hooks/` and `skills/`.
- CI secrets stay on the servers: GitHub Actions secret and GitLab CI variable
  `SIXLABORS_LICENSE_KEY` (D-22). Branch protection is ruleset 28564515 on GitHub (D-15).
- Claude Code memory on the old device held only two notes; both are covered by repository
  rules (handover triggers: `.claude/skills/handover/SKILL.md` and D-21; approval gates:
  `docs/modernization/ROADMAP.md` and `progress.json`). Nothing else needs to move.

## 2. Not in git: the owner recreates these on the new device

Agents never handle secret values; the owner does these steps.

| Item | Why it is not in git | What to do |
| --- | --- | --- |
| `.env` (repository root) | Ignored by `.gitignore`; holds local secrets | Copy `.env.example` to `.env` and fill the values yourself; `docker-compose.yml` reads `SA_PASSWORD`, `MONGO_INITDB_ROOT_USERNAME`, `MONGO_INITDB_ROOT_PASSWORD`, `MINIO_ROOT_USER` and `MINIO_ROOT_PASSWORD`, and `.env.example` names the rest. Do not reuse the deleted Brevo key (D-18). |
| GitHub CLI login | Per-device credential | `gh auth login` as `duochou042004` (HTTPS); check with `gh auth status` (never with `--show-token`, D-14). |
| Git identity | Per-device config | Set `user.name` `duochou042004` and the same email as before (see `git log -1 --format=%ae` on `develop`). |
| `.claude/settings.local.json` | Per-user file; the repository `.gitignore` has no entry, only the old device's global gitignore ignored it | Optional: it only enabled the personal `ponytail` plugin; install and safe settings in `docs/harness/PONYTAIL_PLUGIN.md`. Keep it out of git (for example a global gitignore entry `**/.claude/settings.local.json`). |
| GitLab CLI (`glab`) | Per-device credential | Optional; agents cannot use it inside the sandbox (`progress.json` blockers). |

## 3. Toolchain to confirm

Versions in use on the old devices (2026-12-03; before the 2026-12-19 reinstall), and what the repository requires:

| Tool | Old device | Requirement |
| --- | --- | --- |
| .NET SDK | 10.0.404 (since 2026-12-19: 10.0.405) | `global.json`: 10.0.100 or later feature band (`rollForward: latestFeature`) |
| Node.js | 26.13.1 (since 2026-12-19: 26.15.1) | `.nvmrc` 24 and `web/package.json` `engines`; CI uses Node 24, prefer 24 |
| Python 3 | system | Required: both Claude Code hooks run `python3 -I` |
| Docker (with Compose plugin) or Podman (with podman-compose) | Podman (session 9-13 device: Docker 29.10.2) | One engine is enough, whichever the distribution ships; local E2E, image builds and Gate checks only. Commands use `$CE` (`docs/runbooks/LOCAL_VERIFICATION.md`, "Container engine"). No engine: record container steps as not-run |
| Playwright browsers | `~/.cache/ms-playwright` | `cd web && npx playwright install chromium` before local E2E |
| trivy, semgrep, osv-scanner, gitleaks | installed | Optional scanner section of the runbook |

## 4. First session on the new device

1. The owner clones: `git clone https://github.com/duochou042004/Social-development.git`. The session
   then checks out the branch of the handover itself, as its prompt says:
   `git switch fix/removed-member-subscription` (2026-12-26). If that branch is gone, it was merged: use `develop`.
2. Confirm the handover record: `python3 -I .claude/skills/handover/scripts/check_handover.py`
   must print only PASS lines.
3. Spot check: `dotnet test tests/MessagingApp.Tests -c Debug` (recorded 557 passed / 24
   skipped on 2026-12-26) and `cd web && npm ci && npm run lint`. Inside the Claude Code sandbox use the
   variants in `docs/runbooks/LOCAL_VERIFICATION.md`.
4. Start Claude Code in the clone and give it the prompt in
   `docs/modernization/handoff/NEXT_SESSION_GOAL.md` of the handover branch, not of `develop` (next task in `progress.json` `nextTask`).

Sandbox differences between devices (masked hidden files, blocked paths) are expected; record
them in `docs/modernization/HANDOFF.md` section 3 rather than changing `.claude/settings.json`
(agents never loosen their own sandbox).
