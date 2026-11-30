#!/usr/bin/env python3
"""Check that only a QA verdict was recorded between two commits (merge-pr gate 6).

Passes (exit 0) when, between <reviewed-sha> and <head-sha>:
  - no file other than progress.json changed, and
  - progress.json differs only by the top-level `updated` value and by entries appended to
    lists somewhere under `evidence` (for example evidence.<session>.independentQA or .checks).
Anything else (edited or removed entries, new keys, changes outside `evidence`) fails (exit 1).

Usage: python3 -I .claude/skills/merge-pr/scripts/verdict_only.py <reviewed-sha> <head-sha> [--repo DIR]
Read-only: runs `git diff --name-only` and `git show`.
"""
import argparse
import json
import subprocess
import sys


def git(repo, *args):
    res = subprocess.run(["git", "-C", repo, *args], capture_output=True, text=True)
    if res.returncode != 0:
        raise SystemExit(f"FAIL: git {' '.join(args)}: {res.stderr.strip()}")
    return res.stdout


def compare(old, new, path, under_evidence, problems):
    if isinstance(old, dict) and isinstance(new, dict):
        for key in sorted(set(old) | set(new)):
            sub = f"{path}.{key}" if path else key
            if path == "" and key == "updated":
                continue
            if key not in new:
                problems.append(f"{sub} removed")
            elif key not in old:
                if not under_evidence:
                    problems.append(f"{sub} added outside evidence")
            else:
                compare(old[key], new[key], sub, under_evidence or sub == "evidence", problems)
    elif isinstance(old, list) and isinstance(new, list):
        if new[:len(old)] != old:
            problems.append(f"{path} existing entries changed")
        elif len(new) > len(old) and not under_evidence:
            problems.append(f"{path} entries appended outside evidence")
    elif old != new:
        problems.append(f"{path} changed")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("reviewed")
    ap.add_argument("head")
    ap.add_argument("--repo", default=".")
    a = ap.parse_args()
    files = [f for f in git(a.repo, "diff", "--name-only", a.reviewed, a.head).split("\n") if f]
    others = [f for f in files if f != "progress.json"]
    if others:
        print(f"FAIL: files other than progress.json changed: {', '.join(others)}")
        return 1
    if not files:
        print("PASS: no change since the reviewed commit")
        return 0
    try:
        old = json.loads(git(a.repo, "show", f"{a.reviewed}:progress.json"))
        new = json.loads(git(a.repo, "show", f"{a.head}:progress.json"))
    except ValueError as e:
        print(f"FAIL: progress.json is not valid JSON: {e}")
        return 1
    problems = []
    compare(old, new, "", False, problems)
    if problems:
        print("FAIL: progress.json changed beyond the verdict: " + "; ".join(problems))
        return 1
    print("PASS: only the verdict and evidence entries were added to progress.json")
    return 0


if __name__ == "__main__":
    sys.exit(main())
