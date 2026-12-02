#!/usr/bin/env python3
"""Stop hook: block ending a turn while the session handover record is stale (D-21).

Registered as a Claude Code `Stop` hook in .claude/settings.json. It reads the hook event as
JSON on stdin and checks two facts in the repository:

1. The GOAL section of docs/modernization/handoff/NEXT_SESSION_GOAL.md names
   progress.json nextTask.id as a whole word.
2. progress.json branch.working is the current branch, or that branch still exists locally
   (work parked on another branch is fine; a merged and deleted branch is stale).

Exit 2 blocks the stop once and shows the reason on stderr. With `stop_hook_active: true` it
exits 0, so the agent is never trapped. Missing or unreadable inputs exit 0 with a warning: a
broken check must never stop a session from ending.
Spec: docs/harness/HANDOVER_TRIGGER_PROPOSAL.md. Tests: test_handover_stop_check.py.
"""
import json
import os
import re
import subprocess
import sys

PROMPT = "docs/modernization/handoff/NEXT_SESSION_GOAL.md"

# Section headers that can follow GOAL in the prompt (template.md and earlier prompts).
NEXT_SECTIONS = r"OPEN OWNER (?:DECISIONS|ITEMS)|GUARDRAILS|HANDOVER|DONE WHEN"


def goal_section(text):
    match = re.search(rf"^GOAL[ \t]*\n(.*?)(?=^(?:{NEXT_SECTIONS})\b|\Z)", text, re.M | re.S)
    return match.group(1) if match else ""


def git(repo, *args):
    try:
        return subprocess.run(["git", "-C", repo, *args], capture_output=True, text=True)
    except OSError:
        return None


def main():
    try:
        event = json.load(sys.stdin)
    except ValueError:
        event = {}
    if not isinstance(event, dict):
        event = {}
    if event.get("stop_hook_active"):
        return 0
    repo = os.environ.get("CLAUDE_PROJECT_DIR") or event.get("cwd") or "."
    try:
        with open(os.path.join(repo, "progress.json"), encoding="utf-8") as handle:
            progress = json.load(handle)
        with open(os.path.join(repo, PROMPT), encoding="utf-8") as handle:
            prompt = handle.read()
    except (OSError, ValueError) as error:
        print(f"handover_stop_check: skipped ({error})", file=sys.stderr)
        return 0
    next_task = progress.get("nextTask") if isinstance(progress, dict) else None
    branch = progress.get("branch") if isinstance(progress, dict) else None
    if not isinstance(next_task, dict) or not isinstance(branch, dict):
        print("handover_stop_check: skipped (progress.json has an unexpected shape)",
              file=sys.stderr)
        return 0

    reasons = []
    next_id = str(next_task.get("id", "")).strip()
    if next_id and not re.search(rf"(?<![\w.-]){re.escape(next_id)}(?![\w-]|\.\w)",
                                 goal_section(prompt)):
        reasons.append(f"{PROMPT} GOAL does not name nextTask {next_id}")

    working = str(branch.get("working", "")).strip()
    head = git(repo, "branch", "--show-current")
    if head is not None and head.returncode == 0 and working:
        current = head.stdout.strip()
        exists = git(repo, "rev-parse", "--verify", "--quiet", f"refs/heads/{working}")
        if working != current and exists is not None and exists.returncode != 0:
            reasons.append(f"progress.json branch.working={working} no longer exists "
                           f"(current: {current or 'detached HEAD'})")

    if reasons:
        print("Handover record is stale: " + "; ".join(reasons)
              + ". Run the handover skill (.claude/skills/handover/SKILL.md) before stopping.",
              file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main())
