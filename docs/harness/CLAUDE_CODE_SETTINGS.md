# Claude Code Settings for This Repository (owner task H-4)

> Status 2026-11-30 (updated after owner decisions): project file `.claude/settings.json` holds the
> template deny/ask plus the owner-approved additions in section 2, the guard hook is registered,
> and the owner excluded `gh`, `podman` and `podman-compose` from the sandbox. Session 3
> (2026-11-30): the owner approved all of section 3 and applied it verbatim (verified by real
> commands; sandbox variants in `docs/runbooks/LOCAL_VERIFICATION.md`; glab still fails in the
> sandbox because its token is read from the keyring over D-Bus); the user-tier change in section 4 is not applied (owner decision); the owner confirmed the
> settings and `claude-setting-setup/` was deleted (D-10).
> Source: owner template `claude-setting-setup/settings.json` and the Vietnamese guide in the same
> folder (dated 2026-11-29; folder deleted 2026-11-30). This page keeps the guide's content.

## 1. Owner guidance (summary of the Vietnamese guide)

Keep `deny`/`ask` from the shared template unchanged; adapt `sandbox` and network per project;
do not put hooks into the shared template. Examples of reminders that belong in `CLAUDE.md`
rather than a hook: "work inline first; use a subagent only for independent review" and
"resume the reviewer instead of creating a new one". Three tiers:

| Tier | File | Contents |
| --- | --- | --- |
| 1. Shared, every project | `~/.claude/settings.json` | `deny` for secrets (`.env`, keys, credentials), `ask` for force push and `reset --hard`; sandbox skeleton (`enabled`, `autoAllowBashIfSandboxed`, `allowUnsandboxedCommands: false`); only a few common domains (GitHub, npm, PyPI) |
| 2. Per project | `.claude/settings.json` | Project `allowWrite`, `allowedDomains`, `excludedCommands` (Maven, pnpm, podman, ...). These arrays **merge** with tier 1, so write only the additions. Project-specific denies (for example push to `master`/`develop`, volume deletion). Hooks if the project needs them |
| 3. Hooks | Only when really needed | Reminders belong in `CLAUDE.md`: loaded every session, no script, no `jq`/`flock` dependency, easy to edit. A `SessionStart` hook is worth it only for dynamic data (for example "this session already used 3 subagents"). A `PreToolUse` deny hook is worth it when a real block is needed: a reminder can be forgotten, a deny cannot be bypassed |

| Project type | Use |
| --- | --- |
| Small, few subagents | `CLAUDE.md` only |
| Large, many agents (like EngLMS) | `CLAUDE.md` plus an agent-policy hook |

Why the EngLMS `agent-policy.sh` is not in the shared template: it is tied to that project
(agent names in `CHECKOUT_TYPES`, task regex `T-M[0-9]+\.[0-9]+`, references to DEC-094 and
`lib/require-bash.sh`); user-level hooks run in every project, including ones without subagents;
`SessionStart` `additionalContext` costs tokens every session. A reusable version would read its
limits (5/6/5), checkout-agent list and task-ID regex from a small per-project config such as
`.claude/agent-policy.conf`, so projects copy the script and edit only the config.

Optional next step named in the guide: a template set with `~/.claude/settings.json`, a project
`.claude/settings.json`, a `CLAUDE.md` with agent reminders, and the generic `agent-policy.sh`
plus config.

### Owner template (verbatim content of `permissions`)

`deny`: `Read(.env)`, `Read(.env.*)`, `Read(!.env.example)`, `Read(!.env.sample)`,
`Read(!.env.template)`, `Edit(.env)`, `Edit(.env.*)`, `Read(.dev.vars)`, `Read(secrets/**)`,
`Read(.secrets/**)`, `Read(*.pem)`, `Read(*.key)`, `Read(*.p12)`, `Read(*.pfx)`,
`Read(*.keystore)`, `Read(*.jks)`, `Read(*.tfstate)`, `Read(*.tfvars)`,
`Read(credentials.json)`, `Read(service-account*.json)`, `Read(~/.ssh/**)`, `Read(~/.aws/**)`,
`Read(~/.gnupg/**)`, `Read(~/.config/gcloud/**)`, `Read(~/.azure/**)`, `Read(~/.kube/config)`,
`Read(~/.docker/config.json)`, `Read(~/.npmrc)`, `Read(~/.pypirc)`, `Read(~/.netrc)`,
`Read(~/.git-credentials)`, `Read(~/.config/gh/hosts.yml)`.

`ask`: `Bash(git push --force *)`, `Bash(git push -f *)`, `Bash(git reset --hard *)`.

Template `sandbox`: `enabled: true`, `autoAllowBashIfSandboxed: true`,
`allowUnsandboxedCommands: false`, `excludedCommands: ["docker *"]`, `network.allowedDomains`:
`github.com`, `*.github.com`, `*.githubusercontent.com`, `registry.npmjs.org`, `*.npmjs.org`,
`registry.yarnpkg.com`, `pypi.org`, `files.pythonhosted.org`, `crates.io`, `*.crates.io`.

## 2. What is in place (project tier)

`.claude/settings.json`:

- `permissions.deny` and `permissions.ask`: the template entries unchanged, plus two owner
  decisions of 2026-11-30 (`docs/git-governance.md` section 4): deny `Bash(git merge)` and
  `Bash(git merge *)`, and ask `Bash(git push)` and `Bash(git push *)` so every push needs the
  owner's confirmation. They are repeated at project level so the protection holds even before
  the owner applies tier 1. D-19 (2026-11-30, session 3): the owner decided to drop the two push
  asks and to add `git push *` to `sandbox.excludedCommands`, and applied that edit in
  `.claude/settings.json` the same day (agents cannot change their own permissions). Since then
  `permissions.ask` holds only the three template asks (force push twice, `git reset --hard`).
  `gh pr merge` is deliberately not denied (owner decision D-12): agents merge verified pull
  requests through `.claude/skills/merge-pr/SKILL.md`.
- `sandbox`: `enabled`, `autoAllowBashIfSandboxed`, `allowUnsandboxedCommands: false` as in the
  template. Adapted to this project (stricter, except the owner-approved widening noted below):
  - `excludedCommands`: `gh *`, `podman *`, `podman-compose *`, an owner-approved widening added
    by the owner on 2026-11-30
    (`gh` could not read its login because the template denies `~/.config/gh/hosts.yml`, and
    Podman cannot run inside the sandbox). `docker *` is not excluded: Docker is not used here.
    The exclusion applies only when the command starts with that word, so run them without a
    `cd ... &&` prefix.
  - `allowedDomains`: GitHub and npm only; `registry.yarnpkg.com`, PyPI and crates.io are not
    used by this project.
- `hooks.PreToolUse`: the guard hook `.claude/hooks/guard_bash.py` on `Bash`, registered
  2026-11-30 after the owner accepted it (section 6); live check passed in session.

"Stricter" holds only while the user tier is empty: sandbox arrays merge across tiers, so
applying the template at user level (section 4) brings back `excludedCommands: ["docker *"]` and
the PyPI, yarn and crates.io domains for this project too.

Effect (before session 3): with only these domains, sandboxed commands could not reach NuGet,
GitLab, scanner databases or the Playwright CDN, and Podman cannot run inside the sandbox. The
owner applied section 3 on 2026-11-30; see the status note at the top.

Observation for the owner: the template's `Read(!.env.example)`-style entries sit in `deny` and
were kept exactly as instructed. Observed 2026-11-30: the sandbox does not treat the leading `!`
as an exception, so `.env.example` is masked from Bash commands; the Read tool can still read
it. If Bash access to `.env.example` matters, the owner can change the template.

## 3. Widening this project needs (owner approves or applies; agents must not)

Add to `.claude/settings.json` (shared with the team) or `.claude/settings.local.json`
(machine-only). Arrays merge with tier 1.

| Setting | Values | Needed for |
| --- | --- | --- |
| `sandbox.excludedCommands` | `podman *`, `podman-compose *` | Podman needs user namespaces and its own networking; it cannot run inside the sandbox (replaces the template's `docker *`) |
| `sandbox.network.allowedDomains` | `api.nuget.org`, `globalcdn.nuget.org` | `dotnet restore`, `dotnet list package --vulnerable/--outdated` |
| same | `gitlab.com` | `glab` read-only CI data |
| same | `mirror.gcr.io`, `ghcr.io` | trivy vulnerability database (GitHub content hosts already covered) |
| same | `semgrep.dev` | semgrep registry rule packs |
| same | `api.osv.dev`, `osv-vulnerabilities.storage.googleapis.com` | osv-scanner |
| same | `cdn.playwright.dev`, `playwright.download.prss.microsoft.com` | `npx playwright install chromium` |
| `sandbox.network.allowLocalBinding` | `true` | Binding local ports (`vite preview` 5173, API 5071). On Linux each sandboxed command has its own network, so E2E still needs either one command that starts the servers and runs Playwright, or the servers excluded from the sandbox (for example `npx vite preview *`, `podman *`) |
| `sandbox.filesystem.allowWrite` | `~/.nuget/packages`, `~/.local/share/NuGet`, `~/.dotnet`, `~/.npm`, `~/.cache/ms-playwright`, `~/.cache/trivy`, `~/.semgrep` | Tool caches outside the repository |

Container registries (`mcr.microsoft.com`, `docker.io`, `quay.io`) are not needed in the sandbox
list while `podman *` is excluded, because Podman then runs outside it. Verify each entry after
enabling: the sandbox reports blocked hosts and paths; add only what a real command needed.

Not proposed: `allowUnsandboxedCommands: true`, `allowAllUnixSockets`, broad wildcards such as
`*.microsoft.com` or `*.googleapis.com`.

## 4. User tier (`~/.claude/settings.json`): proposal, not applied

The file exists with three app keys (`enableWorkflows`, `agentPushNotifEnabled`,
`inputNeededNotifEnabled`). Following the three-tier model, the proposal adds the template's
`permissions` and `sandbox` blocks verbatim and keeps the existing keys. Unified diff (deny list
shortened here; it is the full template list):

```diff
 {
   "enableWorkflows": true,
   "agentPushNotifEnabled": true,
-  "inputNeededNotifEnabled": true
+  "inputNeededNotifEnabled": true,
+  "permissions": {
+    "deny": [ ...32 entries from the template, unchanged... ],
+    "ask": [
+      "Bash(git push --force *)",
+      "Bash(git push -f *)",
+      "Bash(git reset --hard *)"
+    ]
+  },
+  "sandbox": {
+    "enabled": true,
+    "autoAllowBashIfSandboxed": true,
+    "allowUnsandboxedCommands": false,
+    "excludedCommands": ["docker *"],
+    "network": {
+      "allowedDomains": [ ...10 domains from the template, unchanged... ]
+    }
+  }
 }
```

Impact: applies to every project on this machine, including ones with their own policies
(for example EngLMS). Only the owner applies it.

## 5. Project-specific denies: decided 2026-11-30

Owner decision: option 3 in practice. The hook carries the full rule set (`docs/git-governance.md`
section 4); `permissions.deny` adds `git merge` and `permissions.ask` covered every `git push` until D-19. The
original options are kept below for the record.

The guide suggests project denies (push to `main`/`develop`, volume deletion). The H-4 rule
"deny/ask identical to the template" and these extra denies conflict, so they are not in the
file yet. Options:

1. Add them to `.claude/settings.json` `permissions.deny` (simple prefix patterns, for example
   `Bash(git push origin main)`, `Bash(git push origin main *)`, same for `develop`,
   `Bash(git push * HEAD:main)`, `Bash(podman volume rm *)`, `Bash(podman volume prune*)`,
   `Bash(podman system reset*)`, `Bash(podman compose down -v*)`, `Bash(podman-compose down -v*)`,
   `Bash(dotnet ef database drop*)`, `Bash(git clean *)`).
2. Rely on the guard hook from ADR-0006, which parses common shell spellings and also catches
   spellings that prefix patterns miss.
3. Both (recommended): patterns as a cheap first layer, the hook as the real block.

## 6. Guard hook registration: applied 2026-11-30

ADR-0006 is accepted and `.claude/hooks/guard_bash.py` passes its test table
(`python3 -I .claude/hooks/test_guard_bash.py`). Registering it changes the agent's own
permissions file, so the owner applies it (or tells the agent to). Diff for
`.claude/settings.json`:

```diff
   "sandbox": {
     ...
-  }
+  },
+  "hooks": {
+    "PreToolUse": [
+      {
+        "matcher": "Bash",
+        "hooks": [
+          {
+            "type": "command",
+            "command": "python3 -I \"$CLAUDE_PROJECT_DIR/.claude/hooks/guard_bash.py\" || exit 2"
+          }
+        ]
+      }
+    ]
+  }
 }
```

`|| exit 2` makes a missing interpreter, a missing script or a crash block the command (fail
closed). The hook adds a block in front of `permissions.ask`, it never allows anything the
permissions would deny. To disable it, remove the `hooks` block.
