#!/usr/bin/env python3
"""Validate a session handover for this repository.

Checks (exit 1 if any FAIL):
  1. progress.json parses and has the required top-level keys.
  2. The goal prompt exists, is not empty, and is under the limit (default 4000) in both
     characters and bytes (`wc -c` counts bytes).
  3. Every repository path the prompt names exists.
  4. The prompt has the required sections.
  5. Every `git status` entry is listed in progress.json branch.uncommitted
     (or the tree is clean and the branch is marked committed).

Usage: check_handover.py [--prompt PATH] [--limit N] [--repo DIR]
Read-only: it never writes files or changes git state.
"""
import argparse
import json
import os
import re
import stat
import subprocess
import sys

REQUIRED_KEYS = ["updated", "phase", "branch", "currentTask", "evidence", "blockers",
                 "decisions", "risks", "nextTask", "handoff", "handoffHistory"]
REQUIRED_SECTIONS = ["START", "GOAL", "GUARDRAILS", "HANDOVER", "DONE WHEN"]
# Repository-relative paths: something/with/slash or a file name with a known extension.
PATH_RE = re.compile(
    r"(?<![\w@/.-])((?:\.?[\w-]+/)+[\w.-]*|[\w.-]+\.(?:md|json|yml|yaml|sln|ts|tsx|cs|csproj|py|sh))(?![\w/-])")
IGNORE_PREFIXES = ("http", "www.", "e.g", "i.e")
SKIP_DIRS = (".git", "node_modules", "bin", "obj", "dist")


def git(repo, *args):
    return subprocess.run(["git", "-C", repo, *args], capture_output=True)


def status_entries(repo):
    """Paths from `git status --porcelain -z`; for renames, the new path."""
    res = git(repo, "status", "--porcelain", "-z", "--untracked-files=normal")
    if res.returncode != 0:
        return None
    parts = res.stdout.decode("utf-8", "surrogateescape").split("\0")
    null_masks = null_mask_mounts()
    entries, i = [], 0
    while i < len(parts):
        item = parts[i]
        i += 1
        if len(item) < 4:
            continue
        code, path = item[:2], item[3:]
        if "R" in code or "C" in code:
            i += 1  # the next field is the original path
        full = os.path.join(repo, path.rstrip("/"))
        # The Claude Code sandbox masks hidden files by mounting something over them (a character
        # device or an empty read-only file, varying between runs); they are not changes. A mount
        # shows as a device number that differs from the parent directory's.
        try:
            st = os.lstat(full)
            if stat.S_ISCHR(st.st_mode) or os.path.abspath(full) in null_masks:
                continue
            # Some sandbox runs show the mask as an empty read-only placeholder instead.
            if (code == "??" and os.path.basename(path).startswith(".") and
                    stat.S_ISREG(st.st_mode) and st.st_size == 0 and not st.st_mode & 0o222):
                continue
        except OSError:
            pass
        entries.append(path)
    return entries


def null_mask_mounts():
    """Paths the sandbox masks by mounting /dev/null over them (Linux); empty elsewhere.

    Only /dev/null mounts count: the sandbox also bind-mounts real directories such as .claude,
    and those must still be reported as changes.
    """
    try:
        with open("/proc/self/mountinfo", encoding="utf-8", errors="replace") as f:
            rows = [line.split() for line in f]
        return {r[4].replace("\\040", " ") for r in rows if len(r) > 4 and r[3] == "/null"}
    except OSError:
        return set()


def listed_paths(branch):
    """Entries of branch.uncommitted; text after ' (' is a comment."""
    return [str(x).split(" (")[0].strip() for x in branch.get("uncommitted", [])]


def covered(entry, listed):
    e = entry.rstrip("/")
    for item in listed:
        l = item.rstrip("/")
        if e == l or e.startswith(l + "/"):
            return True
    return False


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--repo", default=".")
    ap.add_argument("--prompt", default="docs/modernization/handoff/NEXT_SESSION_GOAL.md")
    ap.add_argument("--limit", type=int, default=4000)
    args = ap.parse_args()
    repo = os.path.abspath(args.repo)
    out = []

    def add(level, msg):
        out.append((level, msg))

    # 1. progress.json
    progress = None
    try:
        with open(os.path.join(repo, "progress.json"), encoding="utf-8") as f:
            progress = json.load(f)
        missing = [k for k in REQUIRED_KEYS if k not in progress]
        add("FAIL" if missing else "PASS",
            "progress.json keys" + (f" missing: {', '.join(missing)}" if missing else " present"))
    except (OSError, ValueError) as e:
        add("FAIL", f"progress.json unreadable or invalid JSON: {e}")

    # 2. prompt length
    prompt = None
    try:
        # newline="" keeps CRLF as two characters so the byte count matches `wc -c`.
        with open(os.path.join(repo, args.prompt), encoding="utf-8", newline="") as f:
            prompt = f.read()
    except OSError as e:
        add("FAIL", f"goal prompt not found: {args.prompt} ({e})")
    if prompt is not None and not prompt.strip():
        add("FAIL", f"goal prompt is empty: {args.prompt}")
    elif prompt is not None:
        chars, nbytes = len(prompt), len(prompt.encode("utf-8"))
        ok = chars < args.limit and nbytes < args.limit
        add("PASS" if ok else "FAIL",
            f"goal prompt length {chars} chars / {nbytes} bytes (limit < {args.limit} for both)")

        # 3. referenced paths
        top = set(os.listdir(repo))
        basenames = set()
        for root, dirs, files in os.walk(repo):
            dirs[:] = [d for d in dirs if d not in SKIP_DIRS]
            basenames.update(files)
        refs, missing = set(), []
        for m in PATH_RE.finditer(prompt):
            p = m.group(1).rstrip(".,;:)")
            if p.startswith(IGNORE_PREFIXES) or "@" in p or p.startswith("~"):
                continue
            if "/" in p:
                first, last = p.split("/")[0], p.rstrip("/").split("/")[-1]
                # Slash-separated words ("CI/issue/PR") are prose, not paths.
                if first not in top and not os.path.splitext(last)[1]:
                    continue
                refs.add(p)
                if not os.path.exists(os.path.join(repo, p)):
                    missing.append(p)
            elif os.path.splitext(p)[1]:
                # Bare file name: must exist somewhere in the repository.
                refs.add(p)
                if p not in basenames:
                    missing.append(p)
        # Branch names (feature/x, docs/x) are not files; allow them if git knows the ref.
        missing = sorted(set(p for p in missing
                             if git(repo, "rev-parse", "--verify", "--quiet", p).returncode != 0))
        add("FAIL" if missing else "PASS",
            f"{len(refs)} path references checked" + (f"; missing: {', '.join(missing)}" if missing else ", all exist"))

        # 4. sections
        absent = [s for s in REQUIRED_SECTIONS if not re.search(rf"^{s}\b", prompt, re.M)]
        add("WARN" if absent else "PASS",
            "prompt sections" + (f" missing: {', '.join(absent)}" if absent else " present"))

    # 5. working tree vs progress.json
    if progress is not None:
        branch = progress.get("branch", {})
        if not isinstance(branch, dict):
            add("FAIL", "progress.json branch must be an object")
            branch = {}
        entries = status_entries(repo)
        if entries is None:
            add("FAIL", "git status failed; is --repo a git repository?")
        elif branch.get("committed") is True:
            add("FAIL" if entries else "PASS",
                "branch marked committed" + (f" but {len(entries)} uncommitted git status entries exist" if entries else " and working tree clean"))
        else:
            listed = listed_paths(branch)
            unlisted = [e for e in entries if not covered(e, listed)]
            add("FAIL" if unlisted else "PASS",
                f"{len(entries)} git status entries" +
                (f"; not in branch.uncommitted: {', '.join(unlisted)}" if unlisted else ", all listed in progress.json"))
        cur = git(repo, "branch", "--show-current").stdout.decode().strip()
        if branch.get("working") and branch.get("working") != cur:
            add("FAIL", f"progress.json branch.working={branch.get('working')} but current branch is {cur}")

    for level, msg in out:
        print(f"{level}: {msg}")
    return 1 if any(level == "FAIL" for level, _ in out) else 0


if __name__ == "__main__":
    sys.exit(main())
