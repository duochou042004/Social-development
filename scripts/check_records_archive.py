#!/usr/bin/env python3
"""Check that nothing was lost when closed records moved to docs/history/.

Compares progress.json and docs/modernization/HANDOFF.md of a commit with the working tree:
  - every evidence.session<N> is still live or equals docs/history/evidence/session-<N>.json
    (session 1 was recorded in top-level evidence keys; they are the keys of session-1.json);
  - every entry of the record lists is still live or equals an entry in
    docs/history/progress-archive.json;
  - every line of HANDOFF.md section 2 is still live or in docs/history/SESSION_LOG.md.
Exit 1 with a LOST line otherwise. EDITED lines name live records that changed; that can be
right, so the reviewer reads them.

Usage: python3 -I scripts/check_records_archive.py <commit before the move> [--repo DIR]
Read-only. Self-test: python3 -I scripts/check_records_archive.py --self-test
"""
import json
import os
import subprocess
import sys

LISTS = ["completed", "tasks", "backlog", "risks", "blockers", "decisions", "handoffHistory"]
STATE = ["updated", "phase", "branch", "currentTask", "nextTask", "handoff", "context"]


def same(a, b):
    """Equal as JSON; Python's == would accept 1 == true and 1 == 1.0."""
    return json.dumps(a, sort_keys=True) == json.dumps(b, sort_keys=True)


def check_json(old, new, archive, evidence):
    """evidence maps a session number to the content of its archive file."""
    out = []
    for key, value in old["evidence"].items():
        live = new["evidence"].get(key)
        number = key.removeprefix("session")
        stored = evidence.get(number) if number.isdigit() else evidence.get("1", {}).get(key)
        if not (same(live, value) or same(stored, value)):
            out.append(("LOST" if live is None else "EDITED", f"evidence.{key}"))
    for name in LISTS:
        live, stored = new.get(name, []), archive.get(name, [])
        for i, item in enumerate(old.get(name, [])):
            if any(same(item, x) for x in live + stored):
                continue
            ident = item.get("id") if isinstance(item, dict) else None
            edited = ident and any(isinstance(x, dict) and x.get("id") == ident for x in live)
            out.append(("EDITED" if edited else "LOST", f"{name}[{i}] {ident or ''}".strip()))
    for key, value in old.items():  # state keys are rewritten by every session
        if key not in ["evidence", *LISTS, *STATE]:
            if not (same(new.get(key), value) or same(archive.get(key), value)):
                out.append(("LOST", key))
    return out


def check_text(old, new, log):
    kept = set(new.splitlines()) | set(log.splitlines())
    out, section = [], ""
    for number, line in enumerate(old.splitlines(), 1):
        if line.startswith("## "):
            section = line
        if line.strip() and line not in kept:
            lost = section.startswith("## 2.") and not line.startswith("#")
            out.append(("LOST" if lost else "EDITED", f"HANDOFF.md:{number} {line[:80]}"))
    return out


def self_test():
    old = {"evidence": {"date": "d", "session2": {"n": 1}, "session3": {"n": 3}},
           "tasks": [{"id": "T1", "s": "done"}, {"id": "T2", "s": "open"}], "environment": {"x": 1}}
    new = {"evidence": {"session3": {"n": 3}}, "tasks": [{"id": "T2", "s": "open"}]}
    archive = {"tasks": [{"id": "T1", "s": "done"}], "environment": {"x": 1}}
    evidence = {"1": {"date": "d"}, "2": {"n": 1}}
    assert check_json(old, new, archive, evidence) == []
    assert check_json(old, new, archive, {"1": {"date": "d"}, "2": {"n": True}}) == [
        ("LOST", "evidence.session2")]
    assert check_json(old, new, archive, {"2": {"n": 1}}) == [("LOST", "evidence.date")]
    assert check_json(old, new, {}, evidence) == [("LOST", "tasks[0] T1"), ("LOST", "environment")]
    new["tasks"][0]["s"] = "done"
    assert check_json(old, new, archive, evidence) == [("EDITED", "tasks[1] T2")]
    text = "## 2. Log\n- a\n- b\n## 3. Notes\n- c\n"
    assert check_text(text, "## 2. Log\n- b\n## 3. Notes\n- c\n", "- a\n") == []
    assert [x[0] for x in check_text(text, "## 2. Log\n- b\n", "")] == ["LOST", "EDITED", "EDITED"]
    print("self-test passed")
    return 0


def main(argv):
    if argv == ["--self-test"]:
        return self_test()
    if len(argv) not in (1, 3) or (len(argv) == 3 and argv[1] != "--repo"):
        print(__doc__)
        return 2
    commit, repo = argv[0], argv[2] if len(argv) == 3 else "."

    def old_file(path):
        return subprocess.run(["git", "-C", repo, "show", f"{commit}:{path}"], check=True,
                              capture_output=True).stdout.decode("utf-8")

    def live_file(path):
        with open(os.path.join(repo, path), encoding="utf-8") as handle:
            return handle.read()

    folder = "docs/history/evidence"
    evidence = {name[len("session-"):-len(".json")]: json.loads(live_file(f"{folder}/{name}"))
                for name in os.listdir(os.path.join(repo, folder))}
    out = check_json(json.loads(old_file("progress.json")), json.loads(live_file("progress.json")),
                     json.loads(live_file("docs/history/progress-archive.json")), evidence)
    handoff = "docs/modernization/HANDOFF.md"
    out += check_text(old_file(handoff), live_file(handoff),
                      live_file("docs/history/SESSION_LOG.md"))
    for level, what in out:
        print(f"{level}: {what}")
    lost = sum(level == "LOST" for level, _ in out)
    print(f"{'FAIL' if lost else 'PASS'}: {lost} lost, {len(out) - lost} edited since {commit}")
    return 1 if lost else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
