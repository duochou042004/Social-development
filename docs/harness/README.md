# Agent Harness and Harness-to-Harness (HoH) Quality Workflow

> Status: **Accepted by the owner 2026-11-30 (owner task H-2).** Built in session 2: handover
> skill (H-3), project settings (H-4), `verifier` agent, `qa-review` and `verify` skills, guard
> hook with test table. On 2026-11-30 the owner accepted the hook with its documented limits and
> it was registered in `.claude/settings.json`, aligned with `docs/git-governance.md`
> (section 7). Decision record: [ADR-0006](../adr/0006-harness-to-harness-quality-workflow.md).

## 1. Purpose

The owner wants a structured, process-driven way of working with AI agents that prevents junk
systems and low-quality code. This design adds the smallest set of rules and Claude Code
mechanisms that make two things hard to skip:

1. every unit of work has a fixed input and a fixed, checkable output;
2. the output is accepted only by a party that did not produce it.

It builds on what already exists: `AGENTS.md` (rules and task loop), `progress.json` (state),
the `handover` skill (handover protocol), the runbooks and the roadmap gates. It does
not introduce an orchestration framework.

## 2. Vocabulary

| Term | Meaning |
| --- | --- |
| Harness | A bounded unit of agent work (one task-loop pass on one task ID, or one session) with the contract in section 3 |
| Executing harness (EH) | The session or agent that plans and makes the change |
| Verifying harness (VH) | A different session or subagent that did not write the change and decides accept or reject |
| Harness-to-harness (HoH) | EH hands its contract outputs to a VH; only an accepted verdict moves the task to done |
| Handover | HoH between sessions: the outgoing session is the EH, the incoming session first acts as VH of the handover record |
| Gate | A roadmap gate (G0, G1, ...) decided by the owner, never by an agent |

## 3. The harness contract

Inputs (fixed before work starts):

| Input | Source |
| --- | --- |
| Goal prompt | Owner message, or `docs/modernization/handoff/NEXT_SESSION_GOAL.md` |
| Task spec with acceptance criteria | `docs/modernization/ROADMAP.md` or `progress.json` `backlog`; copied to `progress.json` `currentTask` |
| Current state | `progress.json`, `git status`, branch |
| Allowed scope | Files/areas named in `currentTask.plan`; anything else is out of scope |
| Guardrails | `AGENTS.md` hard guardrails, `.claude/settings.json`, roadmap gate status |

Outputs (all required; missing output means reject):

| Output | Form |
| --- | --- |
| Change | A diff on the task branch (or, without commit permission, a file-by-file list in `progress.json` `branch.uncommitted`) |
| Evidence | Each command run, exit status and key numbers; "not run" plus reason for anything skipped (`progress.json` `evidence`, and the PR) |
| Self-check | Acceptance criteria listed one by one with met / not met |
| Handoff record | `progress.json` task status, risks, decisions, `nextTask`; decisions also in `RISK_DECISION_LOG.md` |

Verdict (written by the VH, never by the EH):

| Field | Content |
| --- | --- |
| `task`, `date` | Task ID and date of the verdict |
| `reviewer` | Which session/agent; must differ from the author |
| `headSha` | Commit reviewed; required for a pull request so the merge can check the verdict is fresh |
| `result` | accept, or reject |
| `reRun` | Commands the VH re-ran itself, with results |
| `criteria` | Each acceptance criterion: verified / failed / not verifiable (why) |
| `scope` | Files changed outside the plan, if any |
| `corrections` | Numbered corrections (file or section, problem, fix) |
| `notVerifiedByQA` | What the VH could not re-run, and why |

Stored in `progress.json` as an entry of the `independentQA` list; the exact JSON is in
`.claude/skills/qa-review/SKILL.md`. This format replaces the looser session 1 entries (which used
`notReproducedByQA`).

## 4. Flow

```text
 owner goal / task spec
        |
        v
 [EH] plan -> implement -> self-check -> outputs (diff, evidence, handoff record)
        |                                         |
        |                                         v
        |                              [VH] re-run checks, check scope and criteria
        |                                         |
        |          reject (numbered corrections)  |  accept
        +<----------------------------------------+-------------> record verdict, task done
   (max 2 reject loops, then stop and ask the owner)                    |
                                                                         v
                                                          next task, or gate -> owner decides
```

Independence rules for the VH:

1. It did not write the change and does not see the author's chat; it reads only the repository
   and the contract outputs.
2. It re-runs checks instead of trusting recorded evidence; anything it cannot re-run is marked
   "not verifiable" with the reason, never "pass".
3. It is read-only: it reports corrections, the EH applies them. This keeps authorship clear.
4. It checks scope: a change outside the planned files is a reject reason unless the plan is
   updated and justified.
5. A VH may accept documentation tasks with corrections applied by the EH afterwards only when
   every correction is factual and listed; code changes need a second VH pass after corrections.

Session handover uses the same contract. The incoming session's first task is to verify the
handover record: `git status` matches `branch.uncommitted`, every file named in the goal prompt
exists, `nextTask` is consistent with `HANDOFF.md`, and one recorded check is spot re-run. Only
then does it start new work. The handover skill (H-3) produces the record; this rule consumes it.

## 5. Mapping to Claude Code mechanisms

The owner's guidance (preserved in [CLAUDE_CODE_SETTINGS.md](CLAUDE_CODE_SETTINGS.md)) is:
reminders go in `CLAUDE.md`, hooks only where a real block is needed.

| Concept | Mechanism | File | Status |
| --- | --- | --- | --- |
| Rules, task loop, reminders (work inline first; subagents only for independent review; resume a reviewer instead of creating a new one) | `CLAUDE.md` imports `AGENTS.md` | `AGENTS.md` | HoH section added |
| State and contract record | JSON file | `progress.json` | Exists |
| Handover procedure | Project skill | `.claude/skills/handover/` | Built in H-3 |
| Verification procedure (runbook as a repeatable step that writes evidence) | Project skill | `.claude/skills/verify/` | Built |
| VH procedure (contract checklist, verdict format) | Project skill used by the verifier | `.claude/skills/qa-review/` | Built |
| Merge and branch cleanup after all gates (owner decision D-12) | Project skill | `.claude/skills/merge-pr/` | Built |
| Independent verifier | Subagent with no Edit/Write tools | `.claude/agents/verifier.md` | Built |
| Dependency patching | Project skill wrapping the runbook | `.claude/skills/dependency-patch/` | Later, when T1.1 starts |
| Hard blocks | `permissions.deny` / `ask` plus one `PreToolUse` hook | `.claude/settings.json`, `.claude/hooks/guard_bash.py` | Active 2026-11-30: deny `git merge`, hook registered; the ask on every `git push` was dropped by the owner under D-19 (2026-11-30), force pushes still ask |
| Secret protection | `permissions.deny` on secret paths (owner template) | `.claude/settings.json` | H-4 |
| Process isolation and network allow-list | `sandbox` | `.claude/settings.json` | H-4; owner excluded `gh`, `podman`, `podman-compose` 2026-11-30; further widening needs owner approval |

Hook scope (hard blocks only, `PreToolUse` on `Bash`, exit code 2 with a reason):

- `git push` to anything but a topic branch (`feature/`, `fix/`, `docs/`, `chore/`, `qa/`,
  `release/`, `hotfix/`; `docs/git-governance.md` section 4) in common spellings, so `main`,
  `master`, `develop`, tags, `--tags`, `--all` and `--mirror` are refused; a bare push or `HEAD`
  is checked against the current branch and any branch checked out earlier in the same command.
  One exception, the GitLab mirror rule: `develop`/`main`/`master` may be pushed to the remote
  `gitlab` only as the exact `origin/<branch>` tracking ref;
- owner-only approvals (agents run `gh` as the owner's account, D-13): `gh pr review --approve`,
  an approving review through `gh api` (REST `event=APPROVE` or GraphQL `event: APPROVE`), and
  `RELEASE-APPROVED` in what a `gh` write command sends (arguments, `gh api` field values, body
  or input files named with `--body-file`, `-F`, `--input` or `=@file`, resolved through `$VARS`,
  `~` and an earlier `cd`, or a stdin body); a named file the hook cannot read is refused (fail
  closed). Read-only `gh` commands may mention the marker, for example in a `--jq` filter;
- printing the owner's GitHub token (D-14): `gh auth token`, `gh auth status --show-token`/`-t`,
  `gh auth git-credential`, `gh config get` of a token key, `git credential fill`;
- any force push, `git merge` (merges happen only through GitHub pull requests),
  `git reset --hard`, `git clean`, `git stash drop/clear`, `git branch -D`,
  `git filter-branch`/`filter-repo`;
- volume or data deletion: `podman|docker volume rm|prune`, `system reset|prune --volumes`,
  `compose down -v` (all three binaries), `dotnet ef database drop`, `dotnet ef database update 0`.

Why a hook in addition to `permissions.deny`: deny rules match command patterns, so a
spelling the pattern list did not foresee (for example `git push origin HEAD:develop` or
`git push upstream refs/heads/main`) slips past; the hook parses common shell spellings (wrappers, keywords, `bash -c`, `eval`, command
substitution, heredocs fed to a shell, redirections); its known limits are in section 8. GitHub branch protection (F-30) is the
server-side guarantee once the owner enables it (not yet enabled on `main` or `develop` when
checked on 2026-11-30 with `gh api .../branches/<b>/protection`: 404); the hook and permission rules stay as defense in depth and travel with
every clone.

Not used, on purpose:

- No `SessionStart` hook: no dynamic data is needed at session start; `CLAUDE.md` covers it.
- No user-level hooks: they would run in every project (owner guidance).
- No port of the EngLMS `agent-policy.sh`: it is tied to another project's agents and task IDs.
- No plugin: nothing here needs distribution across repositories yet.
- No extra agents beyond `verifier`: other roles are procedures (skills), not separate actors.

## 6. Definition of done per harness

A task is done only when all hold:

1. VH verdict `accept` recorded in `progress.json` (with `headSha` for a pull request).
2. `docs/runbooks/LOCAL_VERIFICATION.md` minimum ran for code changes (backend build + tests,
   frontend lint + type-check + build, both dependency audits), with results.
3. No check claimed that was not run in that session.
4. Diff limited to the planned scope; public contracts in `FEATURE_MAP_AND_CONTRACTS.md` unchanged
   or changed additively.
5. Docs and `progress.json` updated; decisions in `RISK_DECISION_LOG.md`.
6. Roadmap gates are passed by the owner only.
7. For a pull request: merged by the agent through `.claude/skills/merge-pr/SKILL.md` once
   items 1-6, green CI and an up-to-date branch hold; branch cleaned up; owner informed.

Acceptance rule for guard and validator tasks (hooks, checkers; owner decision 2026-11-30): the
task is accepted when the agreed test suite of realistic commands passes and every known limit is
documented in section 8. Bypasses a VH finds that need deliberate evasion or unusual spellings are
added to the suite or to section 8; they reject the task only if an agent would plausibly write
that spelling in normal work, or if a false positive breaks normal work. Server-side controls
(branch protection) are the guarantee; local guards are not expected to parse every shell form.

## 7. Rollout (after owner approval of ADR-0006)

1. Add `.claude/agents/verifier.md`, `.claude/skills/qa-review/`, `.claude/skills/verify/` and
   `.claude/hooks/guard_bash.py` (done 2026-11-30); register the hook in `.claude/settings.json`
   (done 2026-11-30 after owner acceptance; live check: `git branch -D` and `git merge` on
   non-existent refs were blocked in session). The hook is Python rather than bash plus `jq`: parsing quotes, `bash -c`,
   `$(...)` and refspecs is reliable with `shlex`, and `python3` is already required by the
   handover checker. The sandbox
   write-protects `.claude/agents`, `.claude/hooks` and `.claude/skills` from Bash (they stay
   readable), so these files are written with the editor tools (or by the owner); registering the hook in settings needs owner approval.
2. Test the hook with a table of allowed and blocked commands (no real push):
   `python3 -I .claude/hooks/test_guard_bash.py` (done 2026-11-30: 102/102 first, 167/167 after the
   first QA reject, 193/193 after the second QA reject, 209/209 after the third, 245/245 after the
   governance alignment, 307/307 with the merge, approval and token rules; each reject's bypasses and false positives were added to the table).
3. Pilot on roadmap task T1.1; record how many defects the VH found and how many reject loops
   happened. Adjust or remove pieces that add no value after T1.1 and T1.2.

## 8. Risks

| Risk | Mitigation |
| --- | --- |
| Process overhead on small doc tasks | VH may be a short subagent pass; documentation tasks accept with listed corrections (rule 5) |
| Hook false positives block legitimate work | Narrow patterns, test table, owner can disable by editing `.claude/settings.json` |
| VH shares the author's blind spots (same model) | VH re-runs tools and checks criteria, not style; owner reviews at gates |
| Hook depends on `python3` | Registered as `python3 -I ... \|\| exit 2`, so a missing interpreter or a crash in the script blocks the command (fail closed) instead of being a non-blocking hook error; invalid hook input also blocks. If the hook itself is broken, the owner disables it in `.claude/settings.json` |
| Hook over-blocks text the shell would execute or cannot be parsed: backticks or `$(...)` inside double quotes (the shell really runs them), or a command with unbalanced quotes that mentions a blocked command | Use single quotes or a quoted heredoc (`<<'EOF'`) for commit and PR text; single-quoted text and quoted heredoc bodies are not inspected |
| Known limits: the hook cannot see through variables used as command names; git aliases from config files or git config passed via environment (`GIT_CONFIG_COUNT`/`GIT_CONFIG_KEY_n`); `echo ... \| bash` and other piping of generated text into a shell (heredocs fed to a shell directly, through a common wrapper or after `then`/`do` are checked); wrappers that run a quoted command string (`watch -n 60 '...'`, `flock x -c '...'`, `su -c '...'`); shell long options with a value before `-c` (`bash --rcfile x -c '...'`); `cd` into another worktree before a bare push; `git rebase <upstream> <branch>` (which checks out `<branch>`) before a push; a push inside `$(...)` after a checkout in the same command; a wrapper option value equal to a binary name (`find . -name git -exec git push origin main \;`); running script files (`bash script.sh`, `source x.sh`); other interpreters (`python3 -c "os.system(...)"`); other container CLIs (`nerdctl`); deleting volume directories directly (`podman unshare rm -rf ...`). Heredoc detection is not quote-aware, so text such as `echo "<<X"` followed by lines up to `X` hides those lines | It is a guard against mistakes, not against deliberate evasion; `permissions.deny`/`ask`, the sandbox, `AGENTS.md` and server-side branch protection (F-30, owner action) remain the other layers |
| Push checks use branch names, not git configuration: a bare `git push` whose upstream has a different name than the local branch, or `remote.<name>.push` set in a config file, is judged by the local branch name. The mirror rule trusts the remote name `gitlab` and the local remote-tracking ref, so a `gitlab` remote pointing at GitHub or `git update-ref refs/remotes/origin/develop ...` before a mirror push passes (deliberate evasion). `git pull` without `--ff-only` can create a local merge commit and is not blocked. `gh pr merge` is outside the hook's scope | Branch protection on GitHub (owner action); since the D-19 settings edit (2026-11-30) only force pushes ask (K-16); agents use `git pull --ff-only` (`docs/git-governance.md` section 3) |
| Handover checker limits: `check_handover.py` cannot see whether `currentTask.phase` is true (the author declares it), judges only that fields are filled, not whether their content is right, and cannot prove test results or context readings | The incoming session re-runs one recorded check and compares the record with git and CI; the VH judges the content |
| Approval block limits: it inspects `gh` commands only, so `curl` or another HTTP client with the owner's token, a `gh alias`, a body file written after the check, or `RELEASE-APPROVED` hidden by encoding is not caught | `gh` runs outside the sandbox, so the deny rule on `~/.config/gh/hosts.yml` does not keep the token from it; the hook refuses the commands that print the token (D-14), agents never print secrets (`AGENTS.md`), and the owner reviews release merges. Token limits: reading the system keyring directly (for example `secret-tool`), a `gh alias` or a `gh` extension that prints the token is not caught |
| Conservative branch tracking: a bare `git push`, `HEAD` or `@` is blocked if the current branch or any branch checked out earlier in the same command is not a topic branch, is detached or unknown (also `--track origin/develop` and `git checkout develop -- <file>`), or if a checkout target is unknown (`git checkout -`) | Push a named feature branch (`git push origin feature/x`) or run the checkout and the push as separate commands |
