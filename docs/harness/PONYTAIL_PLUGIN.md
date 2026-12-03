# Ponytail Plugin (optional, per developer)

> Written 2026-12-03 (session 8) from the copy installed on the old device: plugin
> `ponytail@ponytail` version 5.3.3, git commit `ebd8654c2c627f721eb8f9c0d1bd4090a29f9e10`,
> from https://github.com/DietrichGebert/ponytail. It is the owner's personal choice, not a
> project requirement: every task loop, gate and skill in this repository works without it.

## 1. What it does

Ponytail is a Claude Code plugin that pushes the agent toward the smallest complete change
(no unrequested features or abstractions, reuse what exists, standard library first) and asks
it to end each reply with what it skipped and any risk. That matches AGENTS.md ("smallest
change that meets the plan", "do not add features"). Where they differ, AGENTS.md and the
repository skills win: ponytail never shortens evidence, independent QA, records in
`progress.json` or the handover.

It adds, through Node.js hooks (`node` must be on the non-interactive PATH):

- `SessionStart`, `SubagentStart`, `UserPromptSubmit` hooks that inject its rules and track the
  level;
- commands `/ponytail [lite|full|ultra|off]` (level; default `full`; "stop ponytail" or
  "normal mode" also turns it off), `/ponytail-help`, `/ponytail-review` (review of current
  changes), `/ponytail-audit` (whole-repo audit), `/ponytail-debt` (reports `shortcut:`
  comments as a debt list; changes nothing), `/ponytail-gain` (impact scoreboard);
- a "band" module that, with its default settings, writes a per-task row (cost, turns, tokens)
  to `~/.config/ponytail/band/<project>.csv` on this machine only.

## 2. Install on a new device

The old device installed it at **local** scope (this project, this user), which is why the
enable flag lives in `.claude/settings.local.json` and not in the committed
`.claude/settings.json`. Keep it that way: agents never edit `.claude/settings.json` to add
plugins (D-26, AGENTS.md).

1. Make sure `node --version` works in a non-interactive shell.
2. In Claude Code, opened in this repository, send these as two separate prompts:
   `/plugin marketplace add DietrichGebert/ponytail`, then
   `/plugin install ponytail@ponytail`, and choose the local (project, this user) scope.
   In the desktop app the same is under the prompt box **+** button, **Plugins**.
3. Before trusting it, look at what the installed version runs (its hook files under the
   plugin's `hooks/` folder): a newer upstream version may differ from 5.3.3 described here.
4. Start a new session. The session start shows "PONYTAIL MODE ACTIVE"; `/ponytail-help` lists
   the commands.
5. `.claude/settings.local.json` should then contain
   `{"enabledPlugins": {"ponytail@ponytail": true}}`. The repository `.gitignore` does not list
   it, so add `**/.claude/settings.local.json` to your global gitignore and never commit it.

## 3. Security settings

- Leave the plugin options `webhookUrl` and `webhookToken` empty. With a webhook set, a row
  per task, including the task name by default, is sent to that address after every turn;
  with it empty nothing leaves the machine. `sendNames` (default on) controls whether task
  names go to a webhook.
- The local ledger (`ledger`, default on) holds per task: start time, project, task name (the
  sidebar name or the first prompt), cost, turns, minutes, tokens, reuse and test counts,
  level and model. Do not put secrets in prompts; turn the ledger off in the plugin options if
  not wanted.
- Plugin hooks run outside the Claude Code sandbox, like the project hooks. Do not install
  other forks or versions without reviewing their hooks first.

## 4. Use in this project

- Level `full` is fine for task loops. Use `lite` or `off` for record-heavy work (merge
  records, handover) if its brevity rule gets in the way of complete evidence.
- `/ponytail-review` and `/ponytail-audit` are extra reviews by the author's own session; they
  never replace the independent `verifier` agent and `qa-review` skill.
- Writing `shortcut:` comments changes code: only when the task plan includes them.
  `/ponytail-debt` is report-only.

## 5. Remove

Run the plugin's own cleanup first (`node scripts/uninstall.js` from the plugin folder; it
removes its mode flag, `~/.config/ponytail/config.json` and its statusline entry), then
`/plugin remove ponytail`, and delete `.claude/settings.local.json` if nothing else is in it.
The cleanup does not delete the task ledger: remove `~/.config/ponytail/band/` yourself if
you do not want to keep it.
