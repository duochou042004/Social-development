#!/usr/bin/env python3
"""Tests for handover_stop_check.py. Run: python3 -I .claude/hooks/test_handover_stop_check.py

Each case builds a throwaway directory under $TMPDIR (a git repository unless the case says
otherwise), writes progress.json and the goal prompt, feeds the hook a Stop event as JSON on
stdin and checks the exit code and stderr. Cases follow docs/harness/HANDOVER_TRIGGER_PROPOSAL.md
section 4. Nothing outside the throwaway directories is touched; they are removed afterwards.
"""
import json
import os
import shutil
import subprocess
import sys
import tempfile

HOOK = os.path.join(os.path.dirname(os.path.abspath(__file__)), "handover_stop_check.py")
PROMPT = os.path.join("docs", "modernization", "handoff", "NEXT_SESSION_GOAL.md")


def prompt_text(goal, owner="", done="Task merged."):
    parts = ["START", "1. Read AGENTS.md.", "", "GOAL", goal, ""]
    if owner:
        parts += ["OPEN OWNER ITEMS (ask; do not decide)", owner, ""]
    parts += ["GUARDRAILS", "- none", "", "HANDOVER", "- at 300K", "", "DONE WHEN", done, ""]
    return "\n".join(parts)


def make_repo(root, git_repo=True, branches=("develop",), current="develop"):
    os.makedirs(os.path.join(root, os.path.dirname(PROMPT)), exist_ok=True)
    if not git_repo:
        return
    env = dict(os.environ, GIT_CONFIG_GLOBAL=os.devnull, GIT_CONFIG_NOSYSTEM="1")

    def run(*args):
        subprocess.run(["git", "-C", root, *args], check=True, capture_output=True, env=env)

    run("init", "-q", "-b", branches[0])
    run("-c", "user.name=t", "-c", "user.email=t@example.invalid",
        "commit", "-q", "--allow-empty", "-m", "init")
    for name in branches[1:]:
        run("branch", name)
    if current != branches[0]:
        run("switch", "-q", current)


def write(root, progress=None, prompt=None, raw_progress=None):
    if raw_progress is not None:
        with open(os.path.join(root, "progress.json"), "w", encoding="utf-8") as handle:
            handle.write(raw_progress)
    elif progress is not None:
        with open(os.path.join(root, "progress.json"), "w", encoding="utf-8") as handle:
            json.dump(progress, handle)
    if prompt is not None:
        with open(os.path.join(root, PROMPT), "w", encoding="utf-8") as handle:
            handle.write(prompt)


def progress(next_id, working="develop"):
    return {"nextTask": {"id": next_id}, "branch": {"working": working}}


def run_hook(root, event=None):
    env = dict(os.environ, CLAUDE_PROJECT_DIR=root)
    payload = json.dumps(event if event is not None else {"hook_event_name": "Stop",
                                                          "stop_hook_active": False})
    result = subprocess.run([sys.executable, "-I", HOOK], input=payload, capture_output=True,
                            text=True, env=env)
    return result.returncode, result.stderr


CASES = []


def case(name):
    def register(func):
        CASES.append((name, func))
        return func
    return register


@case("fresh record: GOAL names nextTask, branch.working is current -> 0")
def _(root):
    make_repo(root)
    write(root, progress("T1.4"), prompt_text("1. Roadmap T1.4: CI gates."))
    return run_hook(root), (0, None)


@case("session 4 incident: GOAL names an older task, branch deleted -> 2, both reasons")
def _(root):
    make_repo(root)
    write(root, progress("T1.3", working="fix/t1-2-image-decoders"),
          prompt_text("1. Roadmap T1.1: patch dependencies."))
    return run_hook(root), (2, ["GOAL does not name nextTask T1.3",
                                "branch.working=fix/t1-2-image-decoders no longer exists"])


@case("nextTask only outside GOAL (DONE WHEN) -> 2")
def _(root):
    make_repo(root)
    write(root, progress("T1.4"), prompt_text("1. Roadmap T1.3.", done="T1.4 merged."))
    return run_hook(root), (2, ["GOAL does not name nextTask T1.4"])


@case("nextTask only in OPEN OWNER ITEMS after GOAL -> 2")
def _(root):
    make_repo(root)
    write(root, progress("T1.7"), prompt_text("1. Roadmap T1.4.", owner="- T1.7 needs a key."))
    return run_hook(root), (2, ["GOAL does not name nextTask T1.7"])


@case("branch.working deleted, current develop, prompt fresh -> 2")
def _(root):
    make_repo(root)
    write(root, progress("T1.4", working="chore/gone"), prompt_text("T1.4"))
    return run_hook(root), (2, ["branch.working=chore/gone no longer exists"])


@case("branch.working exists but is not checked out (parked) -> 0")
def _(root):
    make_repo(root, branches=("develop", "feature/parked"))
    write(root, progress("T1.4", working="feature/parked"), prompt_text("T1.4"))
    return run_hook(root), (0, None)


@case("branch.working is current topic branch -> 0")
def _(root):
    make_repo(root, branches=("develop", "chore/x"), current="chore/x")
    write(root, progress("T1.4", working="chore/x"), prompt_text("Do T1.4."))
    return run_hook(root), (0, None)


@case("stop_hook_active true with a stale record -> 0")
def _(root):
    make_repo(root)
    write(root, progress("T1.3", working="chore/gone"), prompt_text("T1.1"))
    return run_hook(root, {"hook_event_name": "Stop", "stop_hook_active": True}), (0, None)


@case("progress.json missing -> 0 with a warning")
def _(root):
    make_repo(root)
    write(root, prompt=prompt_text("T1.4"))
    return run_hook(root), (0, ["skipped"])


@case("prompt missing -> 0 with a warning")
def _(root):
    make_repo(root)
    write(root, progress("T1.4"))
    return run_hook(root), (0, ["skipped"])


@case("progress.json invalid JSON -> 0 with a warning")
def _(root):
    make_repo(root)
    write(root, raw_progress="{not json", prompt=prompt_text("T1.4"))
    return run_hook(root), (0, ["skipped"])


@case("progress.json is a list -> 0 with a warning")
def _(root):
    make_repo(root)
    write(root, raw_progress="[]", prompt=prompt_text("T1.4"))
    return run_hook(root), (0, ["unexpected shape"])


@case("nextTask is not an object -> 0 with a warning")
def _(root):
    make_repo(root)
    write(root, {"nextTask": "T1.4", "branch": {"working": "develop"}}, prompt_text("T1.4"))
    return run_hook(root), (0, ["unexpected shape"])


@case("branch is not an object -> 0 with a warning")
def _(root):
    make_repo(root)
    write(root, {"nextTask": {"id": "T1.4"}, "branch": []}, prompt_text("T1.4"))
    return run_hook(root), (0, ["unexpected shape"])


@case("whole word: nextTask T1.30, GOAL names T1.3 -> 2")
def _(root):
    make_repo(root)
    write(root, progress("T1.30"), prompt_text("1. Roadmap T1.3."))
    return run_hook(root), (2, ["nextTask T1.30"])


@case("whole word: nextTask T1.3, GOAL names T1.30 only -> 2")
def _(root):
    make_repo(root)
    write(root, progress("T1.3"), prompt_text("1. Roadmap T1.30."))
    return run_hook(root), (2, ["nextTask T1.3"])


@case("whole word: nextTask T1.3 at end of sentence in GOAL -> 0")
def _(root):
    make_repo(root)
    write(root, progress("T1.3"), prompt_text("Next is T1.3."))
    return run_hook(root), (0, None)


@case("whole word: nextTask D-21, GOAL names only D-21-IMPLEMENT -> 2")
def _(root):
    make_repo(root)
    write(root, progress("D-21"), prompt_text("Do D-21-IMPLEMENT."))
    return run_hook(root), (2, ["nextTask D-21"])


@case("not a git repository: branch check skipped, fresh prompt -> 0")
def _(root):
    make_repo(root, git_repo=False)
    write(root, progress("T1.4", working="chore/gone"), prompt_text("T1.4"))
    return run_hook(root), (0, None)


@case("not a git repository: prompt check still applies -> 2")
def _(root):
    make_repo(root, git_repo=False)
    write(root, progress("T1.4", working="chore/gone"), prompt_text("T1.3"))
    return run_hook(root), (2, ["GOAL does not name nextTask T1.4"])


@case("empty stdin (no event) with a stale record -> 2")
def _(root):
    make_repo(root)
    write(root, progress("T1.4"), prompt_text("T1.3"))
    env = dict(os.environ, CLAUDE_PROJECT_DIR=root)
    result = subprocess.run([sys.executable, "-I", HOOK], input="", capture_output=True,
                            text=True, env=env)
    return (result.returncode, result.stderr), (2, ["GOAL does not name nextTask T1.4"])


def main():
    base = tempfile.mkdtemp(prefix="handover-stop-test-", dir=os.environ.get("TMPDIR"))
    failures = 0
    try:
        for index, (name, func) in enumerate(CASES):
            root = os.path.join(base, str(index))
            os.makedirs(root)
            (code, stderr), (want_code, want_text) = func(root)
            ok = code == want_code and all(text in stderr for text in (want_text or []))
            if want_code == 0 and want_text is None:
                ok = ok and "stale" not in stderr
            if not ok:
                failures += 1
                print(f"FAIL {name}: exit {code}, stderr: {stderr.strip()}")
    finally:
        shutil.rmtree(base, ignore_errors=True)
    total = len(CASES)
    print(f"{total - failures}/{total} passed")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
