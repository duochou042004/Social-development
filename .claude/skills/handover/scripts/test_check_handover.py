#!/usr/bin/env python3
"""Tests for check_handover.py.

Run: python3 -I .claude/skills/handover/scripts/test_check_handover.py

Each case builds a throwaway git repository under $TMPDIR with a valid record, changes one thing,
runs the checker and compares the exit code and one output line. The names S0 to S8 are the
scenarios of docs/harness/CONTEXT_HANDOFF_AUDIT.md section 4.1.
"""
import json
import os
import subprocess
import sys
import tempfile

CHECKER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "check_handover.py")
PROMPT = "docs/modernization/handoff/NEXT_SESSION_GOAL.md"
ENV = dict(os.environ, GIT_CONFIG_GLOBAL=os.devnull, GIT_CONFIG_NOSYSTEM="1")


def git(root, *args):
    return subprocess.run(["git", "-C", root, "-c", "user.name=t", "-c",
                           "user.email=t@example.invalid", *args],
                          check=True, capture_output=True, text=True, env=ENV).stdout.strip()


def record(base):
    return {
        "updated": "2026-01-01", "phase": {}, "evidence": {}, "blockers": [], "decisions": [],
        "risks": [], "handoff": "Task T1 is half done.",
        "branch": {"working": "feature/x", "baseCommit": base, "committed": True},
        "currentTask": {"id": "T1", "phase": "in-progress", "plan": "Change a.py",
                        "acceptanceCriteria": ["a works"], "nextStep": "Edit a.py"},
        "nextTask": {"id": "T1"},
        "context": {"tokensUsed": 200000, "session": "session 7"},
        "handoffHistory": [{"from": "session 6"}, {"from": "session 7 (second handover)"}],
    }


def put(path, *keys):
    """A change that sets record[path...] to the last argument."""
    *inner, value = keys
    def change(rec):
        target, names = rec, [path, *inner]
        for name in names[:-1]:
            target = target[name]
        target[names[-1]] = value
    return change


def drop(key, name):
    return lambda rec: rec[key].pop(name)


# (name, change to the record, options, expected exit code, expected text in the output)
CASES = [
    ("S0 baseline", None, {}, 0, "PASS: context reading and last handover are both session 7"),
    ("S1 no usage recorded", drop("context", "tokensUsed"), {}, 1, "FAIL: context.tokensUsed"),
    ("S1 no context at all", lambda r: r.pop("context"), {}, 1, "FAIL: context.tokensUsed"),
    ("S1 usage left from an earlier session", put("context", "session", "session 6"), {}, 1,
     "FAIL: context reading is from session 6"),
    ("S2 usage 345K", put("context", "tokensUsed", 345000), {}, 0, "WARN: context.tokensUsed 345000"),
    ("usage exactly 300K", put("context", "tokensUsed", 300000), {}, 0,
     "PASS: context.tokensUsed 300000"),
    ("usage as text", put("context", "tokensUsed", "200K"), {}, 1, "FAIL: context.tokensUsed"),
    ("reading before this session's handover", put("context", "session", "session 8"), {}, 0,
     "WARN: session 8 recorded a reading"),
    ("reading two sessions ahead", put("context", "session", "session 9"), {}, 1,
     "FAIL: context reading is from session 9"),
    ("session without a number", put("context", "session", "today"), {}, 1,
     "write it as 'session <N>'"),
    ("empty history", put("handoffHistory", []), {}, 1, "FAIL: no session number"),
    ("S3 base does not exist", put("branch", "baseCommit", "deadbeef"), {}, 1,
     "FAIL: branch.baseCommit deadbeef does not exist"),
    ("base on another branch", None, {"base": "side"}, 1, "is not an ancestor of HEAD"),
    ("base missing", drop("branch", "baseCommit"), {}, 1, "FAIL: branch.baseCommit is not"),
    ("base is a branch name", put("branch", "baseCommit", "develop"), {}, 1,
     "FAIL: branch.baseCommit is not"),
    ("S4 empty plan", put("currentTask", "plan", ""), {}, 1, "without currentTask.plan"),
    ("S4 empty handoff", put("handoff", " "), {}, 1, "without handoff"),
    ("no criteria", put("currentTask", "acceptanceCriteria", []), {}, 1,
     "without currentTask.acceptanceCriteria"),
    ("no next step", drop("currentTask", "nextStep"), {}, 1, "without currentTask.nextStep"),
    ("not started needs no plan",
     put("currentTask", {"id": "T1", "phase": "not-started"}), {}, 0,
     "PASS: currentTask.phase not-started"),
    ("phase missing", drop("currentTask", "phase"), {}, 1, "FAIL: currentTask.phase is None"),
    ("phase free text", put("currentTask", "phase", "nearly there"), {}, 1,
     "FAIL: currentTask.phase is 'nearly there'"),
    ("S5 uncommitted file", None, {"dirty": True}, 1, "FAIL: branch marked committed but 1"),
    ("S6 next task not in GOAL", put("nextTask", "id", "T2"), {}, 1,
     "FAIL: prompt GOAL does not name nextTask T2"),
    ("next task only a part of a longer ID", put("nextTask", "id", "T"), {}, 1,
     "FAIL: prompt GOAL does not name nextTask T"),
    ("next task missing", put("nextTask", None), {}, 1, "FAIL: nextTask.id is missing"),
    ("prompt with CRLF line ends", None, {"newline": "\r\n"}, 0,
     "PASS: prompt GOAL names nextTask T1"),
    ("prompt with CRLF, wrong next task", put("nextTask", "id", "T2"), {"newline": "\r\n"}, 1,
     "FAIL: prompt GOAL does not name nextTask T2"),
    ("uncommitted is null", put("branch", "uncommitted", None), {}, 1,
     "FAIL: progress.json branch.uncommitted must be a list"),
    ("uncommitted is null, tree not committed",
     put("branch", {"working": "feature/x", "committed": False, "uncommitted": None}), {}, 1,
     "FAIL: progress.json branch.uncommitted must be a list"),
    ("S8 invalid JSON", None, {"raw": "{"}, 1, "FAIL: progress.json unreadable"),
    ("JSON is not an object", None, {"raw": "[]"}, 1, "FAIL: progress.json unreadable"),
]


def run_case(change, options):
    with tempfile.TemporaryDirectory() as root:
        git(root, "init", "-q", "-b", "develop")
        git(root, "commit", "-q", "--allow-empty", "-m", "base")
        base = git(root, "rev-parse", "--short", "HEAD")
        git(root, "switch", "-q", "-c", "side")
        git(root, "commit", "-q", "--allow-empty", "-m", "side")
        if options.get("base") == "side":
            base = git(root, "rev-parse", "--short", "HEAD")
        git(root, "switch", "-q", "-c", "feature/x", "develop")
        rec = record(base)
        if change:
            change(rec)
        with open(os.path.join(root, "progress.json"), "w", encoding="utf-8") as handle:
            handle.write(options.get("raw") or json.dumps(rec))
        os.makedirs(os.path.join(root, os.path.dirname(PROMPT)))
        with open(os.path.join(root, PROMPT), "w", encoding="utf-8",
                  newline=options.get("newline", "\n")) as handle:
            handle.write("START\nRead T2.\n\nGOAL\nFinish T1.\n\nGUARDRAILS\n- none\n\n"
                         "HANDOVER\n- at 300K\n\nDONE WHEN\nT1 merged.\n")
        git(root, "add", "progress.json", PROMPT)
        git(root, "commit", "-q", "-m", "record")
        if options.get("dirty"):
            with open(os.path.join(root, "a.py"), "w", encoding="utf-8") as handle:
                handle.write("x = 1\n")
        return subprocess.run([sys.executable, "-I", CHECKER, "--repo", root],
                              capture_output=True, text=True, env=ENV)


def main():
    failed = 0
    for name, change, options, code, text in CASES:
        res = run_case(change, options)
        if res.returncode != code or text not in res.stdout:
            failed += 1
            print(f"FAIL: {name}: exit {res.returncode}, expected {code} with {text!r}\n"
                  f"{res.stdout}{res.stderr}")
    print(f"{len(CASES) - failed}/{len(CASES)} passed")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
