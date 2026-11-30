#!/usr/bin/env python3
"""PreToolUse guard for the Bash tool (ADR-0006, docs/harness/README.md section 5).

Hard blocks only:
  - git push to anything but a topic branch (feature/, fix/, docs/, chore/, qa/, release/,
    hotfix/), so main, master, develop and tags are refused; the one exception is the mirror
    rule (origin/<branch> pushed to the `gitlab` remote under the same name). Also
    --all/--mirror/--branches/--tags/--follow-tags, any force push, pushes whose refspec cannot
    be resolved ($VAR, xargs), git -c alias.* and -c remote.*.push
  - git merge (merges happen only through GitHub pull requests)
  - approvals only the owner may give (agents run gh as the owner's account): gh pr review
    --approve, an approving review through gh api, and RELEASE-APPROVED in any gh argument,
    body file or stdin body
  - printing the owner's token: gh auth token, gh auth status --show-token, gh auth
    git-credential, gh config get *token*, git credential fill
  - git reset --hard, git clean (except dry run), git stash drop/clear, git branch force
    delete, git filter-branch, git filter-repo
  - podman/docker volume rm/prune, system reset, system prune --volumes, compose down with
    volumes (podman compose, docker compose, podman-compose, docker-compose)
  - dotnet ef database drop, dotnet ef database update 0

It parses common shell spellings (wrappers, keywords, bash -c, eval, $(...), backticks, <(...),
heredocs fed to a shell, redirections, checkout/switch earlier in the same command). Known
limits are in docs/harness/README.md section 8.

Contract: reads the hook JSON on stdin; exit 0 allows, exit 2 blocks with the reason on stderr.
Register as `python3 -I "$CLAUDE_PROJECT_DIR/.claude/hooks/guard_bash.py" || exit 2` so that a
missing interpreter or a crash also blocks. Read-only: it only runs `git branch --show-current`.
Tests: python3 -I .claude/hooks/test_guard_bash.py
"""
import json
import os
import re
import shlex
import subprocess
import sys

PROTECTED = {"main", "master", "develop"}
# Agents push only to topic branches (git governance sections 1 and 4).
TOPIC_RE = re.compile(r"^(feature|fix|docs|chore|qa|release|hotfix)/\S+$")
# Mirror exception: develop/main/master may go to the `gitlab` remote only as the exact
# origin/<branch> tracking ref.
MIRROR_REMOTE = "gitlab"
SHELLS = {"sh", "bash", "zsh", "dash", "ksh"}
CONTAINER = {"podman", "podman-remote", "docker", "podman-compose", "docker-compose"}
# Commands that run another command given in their arguments.
WRAPPERS = {"sudo", "doas", "command", "exec", "nohup", "time", "builtin", "nice", "env",
            "timeout", "xargs", "stdbuf", "watch", "ionice", "chrt", "setsid", "flock",
            "strace", "find", "nsenter", "unbuffer"}
KEYWORDS = {"{", "}", "!", "if", "then", "else", "elif", "do", "while", "until", "coproc"}
GIT_OPTS_WITH_VALUE = {"-C", "-c", "--git-dir", "--work-tree", "--namespace", "--exec-path",
                       "--config-env"}
PUSH_OPTS_WITH_VALUE = {"-o", "--push-option", "--repo", "--receive-pack", "--exec"}
CONTAINER_OPTS_WITH_VALUE = {"--log-level", "--connection", "-c", "--url", "-H", "--host",
                             "--context", "--config", "--root", "--runroot", "--storage-driver",
                             "--cgroup-manager", "--tmpdir", "--identity", "--module",
                             "-f", "--file", "-p", "--project-name", "--env-file", "--profile",
                             "--project-directory", "--ansi", "--progress", "--parallel",
                             "--timeout", "-t"}
EF_OPTS_WITH_VALUE = {"-p", "--project", "-s", "--startup-project", "-c", "--context",
                      "--connection", "--framework", "--configuration", "--runtime", "-r",
                      "--msbuildprojectextensionspath"}
ASSIGN_RE = re.compile(r"^[A-Za-z_][A-Za-z0-9_]*=")
HEREDOC_RE = re.compile(r"(?<!<)<<(-?)\s*(['\"]?)([A-Za-z_][\w.-]*)\2")
SHELL_NAME = (r"(?:(?:/\S*/)?(?:sudo|doas|env|exec|command|timeout|nice|nohup|stdbuf|time|"
              r"setsid|ionice|chrt)(?:\s+\S+)*?\s+)?(?:/\S*/)?(?:ba|z|da|k)?sh\b")
SHELL_BEFORE_HEREDOC_RE = re.compile(r"(?:^|[|;&(]\s*)\s*(?:(?:then|do|else|!|\{)\s+)*" +
                                     SHELL_NAME + r"[^|;&<]*$")
SHELL_AFTER_PIPE_RE = re.compile(r"\|\s*" + SHELL_NAME)
FD_RE = re.compile(r"(?<![\w.-])\d+(?=[<>])")

# Used only when the command cannot be tokenised (for example unbalanced quotes).
FALLBACK = [
    (r"\bgit\b[^\n;&|]*\bpush\b[^\n;&|]*(\s--force\b|\s-[a-zA-Z]*f|\s\+|\s--all\b|\s--mirror\b|\b(main|master|develop)\b)",
     "git push that may target a protected branch or force"),
    (r"\bgit\b[^\n;&|]*\bmerge\b", "git merge"),
    (r"\bgh\b[\s\S]*RELEASE-APPROVED", "RELEASE-APPROVED written through gh"),
    (r"\bgh\b[^\n;&|]*\breview\b[^\n;&|]*(--approve\b|\s-[a-zA-Z]*a)", "gh pr review --approve"),
    (r"\bgit\b[^\n;&|]*\breset\b[^\n;&|]*--hard\b", "git reset --hard"),
    (r"\bgit\b[^\n;&|]*\bclean\b", "git clean"),
    (r"\bgit\b[^\n;&|]*\bstash\s+(drop|clear)\b", "git stash drop/clear"),
    (r"\bgit\b[^\n;&|]*\bbranch\b[^\n;&|]*\s-[a-zA-Z]*D", "git branch -D"),
    (r"\bfilter-(branch|repo)\b", "git history rewrite"),
    (r"\bvolume\s+(rm|prune|remove)\b", "container volume deletion"),
    (r"\bsystem\s+(reset|prune)\b", "container system reset/prune"),
    (r"\bdown\b[^\n;&|]*(\s-[a-zA-Z]*v|\s--volumes\b)", "compose down with volumes"),
    (r"\bef\b[^\n;&|]*\bdatabase\b[^\n;&|]*\b(drop|update\s+0\b)", "database drop"),
]


class Blocked(Exception):
    pass


def current_branch(cwd):
    try:
        res = subprocess.run(["git", "-C", cwd, "branch", "--show-current"],
                             capture_output=True, text=True, timeout=5)
        return res.stdout.strip()
    except (OSError, subprocess.SubprocessError):
        return ""


def short_flags(tokens):
    """Letters of short-option clusters such as -fu -> {'f', 'u'}."""
    letters = set()
    for t in tokens:
        if t.startswith("-") and not t.startswith("--") and len(t) > 1:
            letters.update(t[1:])
    return letters


def positionals(tokens, with_value=()):
    out, skip = [], False
    for t in tokens:
        if skip:
            skip = False
            continue
        if t in with_value:
            skip = True
            continue
        if t.startswith("-"):
            continue
        out.append(t)
    return out


def adjacent(seq, *words):
    n = len(words)
    return any(all(seq[i + k] in w for k, w in enumerate(words))
               for i in range(len(seq) - n + 1))


def truthy_flag(args, name):
    for a in args:
        if a == name:
            return True
        if a.startswith(name + "="):
            return a.split("=", 1)[1].lower() not in ("false", "0", "no")
    return False


# ---------------------------------------------------------------- text level

def strip_heredocs(text):
    """Remove heredoc bodies. Returns (text, shell_scripts, unquoted_bodies).

    Bodies fed to a shell are returned as scripts to check; unquoted bodies are scanned for
    command substitutions; quoted bodies are literal data and ignored.
    """
    out, scripts, unquoted, pending = [], [], [], []
    for line in text.split("\n"):
        if pending:
            delim, dash, to_shell, quoted, body = pending[0]
            if (line.lstrip("\t") if dash else line) == delim:
                pending.pop(0)
                if to_shell:
                    scripts.append("\n".join(body))
                elif not quoted:
                    unquoted.append("\n".join(body))
            else:
                body.append(line)
            continue
        out.append(line)
        for m in HEREDOC_RE.finditer(line):
            to_shell = bool(SHELL_BEFORE_HEREDOC_RE.search(line[:m.start()]) or
                            SHELL_AFTER_PIPE_RE.search(line[m.end():]))
            pending.append((m.group(3), m.group(1) == "-", to_shell, bool(m.group(2)), []))
    for delim, dash, to_shell, quoted, body in pending:  # unterminated heredoc
        (scripts if to_shell else unquoted).append("\n".join(body))
    return "\n".join(out), scripts, unquoted


def substitutions(text, in_double=False):
    """Contents of $(...), <(...), >(...) and backticks that the shell would execute."""
    found, i, n, sq, dq = [], 0, len(text), False, in_double
    while i < n:
        c = text[i]
        if sq:
            if c == "'":
                sq = False
            i += 1
            continue
        if c == "\\":
            i += 2
            continue
        if c == "'" and not dq:
            sq = True
        elif c == '"':
            dq = not dq
        elif c == "`":
            j = text.find("`", i + 1)
            j = n if j < 0 else j
            found.append(text[i + 1:j])
            i = j + 1
            continue
        elif c in "$<>" and i + 1 < n and text[i + 1] == "(" and not (c != "$" and dq):
            depth, j = 1, i + 2
            while j < n and depth:
                depth += {"(": 1, ")": -1}.get(text[j], 0)
                j += 1
            found.append(text[i + 2:j - 1] if depth == 0 else text[i + 2:])
            i = j
            continue
        i += 1
    return found


# ---------------------------------------------------------------- token level

def is_redirect(t):
    return bool(t) and set(t) <= set("<>&|") and ("<" in t or ">" in t)


def split_commands(tokens):
    """Yield (command tokens, here-strings) per simple command; drops redirections."""
    cmd, here, i = [], [], 0
    while i < len(tokens):
        t = tokens[i]
        if is_redirect(t):
            if t == "<<<" and i + 1 < len(tokens):
                here.append(tokens[i + 1])
            i += 2
            continue
        if t and set(t) <= set(";&|()\n"):
            if cmd:
                yield cmd, here
            cmd, here = [], []
        else:
            cmd.append(t)
        i += 1
    if cmd:
        yield cmd, here


def is_target(name):
    return (name in ("git", "gh", "dotnet", "dotnet-ef", "eval", "script") or name in CONTAINER or
            name in SHELLS or name.startswith("git-filter-"))


def unwrap(cmd):
    """Strip assignments, keywords and wrappers. Returns (tokens, via_xargs)."""
    i, via_xargs = 0, False
    while i < len(cmd) and (ASSIGN_RE.match(cmd[i]) or cmd[i] in KEYWORDS):
        i += 1
    cmd = cmd[i:]
    while cmd and os.path.basename(cmd[0]) in WRAPPERS:
        via_xargs = via_xargs or os.path.basename(cmd[0]) == "xargs"
        rest = cmd[1:]
        j = next((k for k, t in enumerate(rest) if is_target(os.path.basename(t))), None)
        if j is None:
            return [], via_xargs
        while (j > 0 and rest[j - 1].startswith("-") and j + 1 < len(rest) and
               is_target(os.path.basename(rest[j + 1]))):
            j += 1  # rest[j] was an option value such as `sudo -u git`
        cmd = rest[j:]
    return cmd, via_xargs


# ---------------------------------------------------------------- command checks

def switched_branch(rest):
    """Branch a `git checkout`/`git switch` moves to: a name, "?" if unknown, None if none."""
    before = rest[:rest.index("--")] if "--" in rest else rest
    for k, a in enumerate(before):
        if a in ("-b", "-B", "-c", "-C", "--create", "--force-create", "--orphan"):
            return before[k + 1] if k + 1 < len(before) else "?"
    if "-" in before or "--detach" in before or "-d" in before:
        return "?"
    pos = [a for a in before if not a.startswith("-")]
    return pos[0] if pos else None


def head_branches(cwd, state):
    """Branches HEAD may point at when a push runs: the current one plus any switched to earlier
    in the same command ("?" when a switch target is unknown). Deliberately conservative."""
    return {current_branch(cwd)} | state.setdefault("switched", set())


def check_push(args, cwd, via_xargs, state):
    if any(a in ("--force", "--force-with-lease", "--force-if-includes") or
           a.startswith("--force-with-lease=") for a in args) or "f" in short_flags(args):
        raise Blocked("force push")
    if any(a in ("--all", "--mirror", "--branches") for a in args):
        raise Blocked("git push --all/--mirror/--branches")
    if via_xargs:
        raise Blocked("git push with arguments from xargs (target cannot be checked)")
    if any(a in ("--tags", "--follow-tags") for a in args):
        raise Blocked("git push of tags (releases and tags are the owner's step)")
    pos = positionals(args, PUSH_OPTS_WITH_VALUE)
    remote = pos[0] if pos else ""
    refspecs = [("HEAD" if r == "$(git branch --show-current)" else r) for r in pos[1:]]

    def topic(name):
        # `git checkout --track origin/feature/x` creates local feature/x.
        return bool(TOPIC_RE.match(name) or
                    ("/" in name and TOPIC_RE.match(name.split("/", 1)[1])))

    def check_head(what):
        heads = head_branches(cwd, state)
        if "?" in heads:
            raise Blocked(f"{what} after a checkout whose target cannot be determined")
        bad = sorted(h or "(detached or unknown)" for h in heads if not topic(h))
        if bad:
            raise Blocked(f"{what} while HEAD may be {bad[0]}, which is not a topic branch "
                          "(feature/, fix/, docs/, chore/, qa/, release/, hotfix/)")

    if not refspecs:
        check_head("git push")
        return
    for spec in refspecs:
        if any(c in spec for c in "$`{"):
            raise Blocked("git push with a refspec that cannot be resolved before it runs")
        if spec.startswith("+"):
            raise Blocked("forced refspec (+)")
        src, _, dst = spec.partition(":")
        target = dst if ":" in spec else src
        if target in ("HEAD", "@"):
            check_head("git push of HEAD")
            continue
        target = target.removeprefix("refs/").removeprefix("heads/")
        source = src.removeprefix("refs/remotes/")
        if remote == MIRROR_REMOTE and target in PROTECTED and source == f"origin/{target}":
            continue  # mirror exception: exact origin/<branch> tracking ref to the mirror
        if target in PROTECTED:
            raise Blocked(f"git push to protected branch {target}")
        if not TOPIC_RE.match(target):
            raise Blocked(f"git push to {target}, which is not a topic branch "
                          "(feature/, fix/, docs/, chore/, qa/, release/, hotfix/)")


def check_git(args, cwd, via_xargs, state):
    sub_idx, configs, i = None, [], 0
    while i < len(args):
        a = args[i]
        if a in GIT_OPTS_WITH_VALUE and i + 1 < len(args):
            if a == "-C":
                cwd = os.path.join(cwd, args[i + 1])
            elif a == "-c":
                configs.append(args[i + 1])
            i += 2
            continue
        if not a.startswith("-"):
            sub_idx = i
            break
        i += 1
    if any(c.lower().startswith("alias.") for c in configs):
        raise Blocked("git -c alias.* (an alias can run any command)")
    if sub_idx is None:
        return
    sub, rest = args[sub_idx], args[sub_idx + 1:]
    takes_value = PUSH_OPTS_WITH_VALUE | {"-e", "--exclude"}
    if any(t in ("--help", "-h") and (k == 0 or rest[k - 1] not in takes_value)
           for k, t in enumerate(rest)):
        return
    if sub in ("checkout", "switch"):
        target = switched_branch(rest)
        if target:
            state.setdefault("switched", set()).add(target)
    elif sub == "push":
        if any(re.match(r"(?i)remote\..*\.(push|mirror)=|push\.default=", c) for c in configs):
            raise Blocked("git -c push configuration with push")
        check_push(rest, cwd, via_xargs, state)
    elif sub == "credential" and rest[:1] == ["fill"]:
        raise Blocked("git credential fill (prints the owner's GitHub token)")
    elif sub == "merge":
        raise Blocked("git merge (no local merges; merge through a GitHub pull request)")
    elif sub == "reset" and "--hard" in rest:
        raise Blocked("git reset --hard")
    elif sub == "clean" and not ("--dry-run" in rest or "n" in short_flags(rest)):
        raise Blocked("git clean")
    elif sub == "stash" and rest[:1] and rest[0] in ("drop", "clear"):
        raise Blocked(f"git stash {rest[0]}")
    elif sub == "branch" and ("D" in short_flags(rest) or
                              (("--delete" in rest or "d" in short_flags(rest)) and
                               ("--force" in rest or "f" in short_flags(rest)))):
        raise Blocked("git branch force delete")
    elif sub in ("filter-branch", "filter-repo"):
        raise Blocked(f"git {sub}")


def check_container(binary, args):
    if "--help" in args:
        return
    pos = positionals(args, CONTAINER_OPTS_WITH_VALUE)
    if adjacent(pos, {"volume"}, {"rm", "prune", "remove"}):
        raise Blocked(f"{binary} volume deletion")
    if adjacent(pos, {"system"}, {"reset"}):
        raise Blocked(f"{binary} system reset")
    if adjacent(pos, {"system"}, {"prune"}) and truthy_flag(args, "--volumes"):
        raise Blocked(f"{binary} system prune --volumes")
    compose = binary.endswith("-compose") or "compose" in pos
    if compose and "down" in pos and (truthy_flag(args, "--volumes") or "v" in short_flags(args)):
        raise Blocked(f"{binary} compose down with volumes")


def check_dotnet(args):
    pos = ["ef" if p == "dotnet-ef" else p for p in positionals(args, EF_OPTS_WITH_VALUE)]
    if adjacent(pos, {"ef"}, {"database"}, {"drop"}):
        raise Blocked("dotnet ef database drop")
    if adjacent(pos, {"ef"}, {"database"}, {"update"}, {"0"}):
        raise Blocked("dotnet ef database update 0")


GH_FILE_OPTS = {"--body-file", "-F", "--input"}
GH_FIELD_OPTS = {"-f", "-F", "--field", "--raw-field"}
GH_WRITE = {("pr", "comment"), ("issue", "comment"), ("pr", "review"), ("pr", "create"),
            ("pr", "edit"), ("issue", "create"), ("issue", "edit"), ("release", "create"),
            ("release", "edit")}
APPROVAL_RE = re.compile(r"RELEASE-APPROVED", re.I)
API_APPROVE_RE = re.compile(r"event\W{0,3}[=:]\W{0,3}APPROVE\b", re.I)
REVIEW_MUTATION_RE = re.compile(r"(add|submit)PullRequestReview", re.I)


def read_body(path, state):
    """Content of a body/input file named on the command line, or None if it cannot be read.

    Expands $VARS (falling back to the sandbox temp folder for $TMPDIR) and ~, and resolves a
    relative path against the payload cwd and any `cd` earlier in the same command.
    """
    if "TMPDIR" not in os.environ:
        path = path.replace("${TMPDIR}", f"/tmp/claude-{os.getuid()}")
        path = path.replace("$TMPDIR", f"/tmp/claude-{os.getuid()}")
    path = os.path.expanduser(os.path.expandvars(path))
    if "$" in path or state.get("cwd") is None and not os.path.isabs(path):
        return None
    try:
        with open(os.path.join(state["cwd"], path) if not os.path.isabs(path) else path,
                  encoding="utf-8", errors="replace") as f:
            return f.read(1_000_000)
    except OSError:
        return None


def gh_text(args, state, api):
    """Text a gh write command sends: for `gh api` only field values and the input file, for
    other commands all arguments plus body files; stdin bodies ('-') use the raw command.
    Raises Blocked when a named body or input file cannot be read (fail closed)."""
    parts = [] if api else list(args)
    if api:  # split attached short-option values: -fevent=APPROVE -> -f event=APPROVE
        args = [p for a in args for p in
                ([a[:2], a[2:]] if a[:2] in ("-f", "-F") and len(a) > 2 else [a])]
    for k, a in enumerate(args):
        name, eq, inline = a.partition("=")
        if api and k > 0 and args[k - 1] in GH_FIELD_OPTS:
            parts.append(a)  # field value
            if not a.partition("=")[2].startswith("@"):
                continue
            name, inline = "--input", a.partition("=")[2][1:]
        elif inline.startswith("@"):  # -F body=@file written as one token
            name, inline = "--input", inline[1:]
        elif api and name in ("-f", "--field", "--raw-field") and eq:
            parts.append(inline)
        short_file = a.startswith("-F") and len(a) > 2 and not a.startswith("--") and not api
        if name in GH_FILE_OPTS or short_file:
            if api and name == "-F" and not inline:
                continue  # gh api -F is --field; its value is handled on the next token
            path = inline or (a[2:] if short_file else (args[k + 1] if k + 1 < len(args) else ""))
            if path == "-":
                parts.append(state.get("raw", ""))
            elif path:
                body = read_body(path, state)
                if body is None:
                    raise Blocked(f"cannot read the gh body or input file {path!r} to check it; "
                                  "use an absolute path or --body")
                parts.append(body)
    return " ".join(parts)


def check_gh(args, state):
    """Only the owner approves: agents use the owner's gh account (docs/git-governance.md)."""
    pos = positionals(args, {"-R", "--repo", "-b", "--body", "-F", "--body-file", "-f",
                             "--field", "--raw-field", "--input", "-X", "--method", "-H",
                             "--header", "-q", "--jq", "-t", "--template"})
    # The owner's token: gh runs outside the sandbox and could print it (D-14).
    if pos[:2] == ["auth", "token"] or pos[:2] == ["auth", "git-credential"]:
        raise Blocked(f"gh {pos[0]} {pos[1]} (prints the owner's GitHub token)")
    if pos[:2] == ["auth", "status"] and (truthy_flag(args, "--show-token") or
                                          "t" in short_flags(args)):
        raise Blocked("gh auth status --show-token (prints the owner's GitHub token)")
    if pos[:2] == ["config", "get"] and any("token" in p.lower() for p in pos[2:]):
        raise Blocked("gh config get of a token (prints the owner's GitHub token)")
    if pos[:2] == ["pr", "review"] and (truthy_flag(args, "--approve") or "a" in short_flags(args)):
        raise Blocked("gh pr review --approve (only the owner approves pull requests)")
    api = pos[:1] == ["api"]
    if not api and tuple(pos[:2]) not in GH_WRITE:
        return  # read-only gh commands may mention RELEASE-APPROVED (for example a --jq filter)
    text = gh_text(args, state, api)
    if APPROVAL_RE.search(text):
        raise Blocked("RELEASE-APPROVED written through gh (only the owner approves releases)")
    if api and (API_APPROVE_RE.search(text) or
                (REVIEW_MUTATION_RE.search(text) and re.search(r"\bAPPROVE\b", text))):
        raise Blocked("approving review through gh api (only the owner approves pull requests)")


def shell_script(args):
    """Script of `sh -c SCRIPT` in any option spelling (-c, -lc, -xc, -c --, -o opt -c,
    -euo pipefail -c); also `script -qc CMD`."""
    k = 0
    while k < len(args):
        a = args[k]
        if a[:1] in "-+" and not a.startswith("--") and len(a) > 1:
            values = sum(1 for ch in a[1:] if ch in "oO")
            if "c" in a[1:]:
                rest = [t for t in args[k + 1 + values:] if t != "--"]
                return rest[0] if rest else None
            k += 1 + values
            continue
        if a.startswith("--"):
            k += 1
            continue
        return None
    return None


def check_command(command, cwd, depth=0, state=None):
    state = {} if state is None else state
    state.setdefault("raw", command)
    state.setdefault("cwd", cwd)
    if depth > 6:
        raise Blocked("command nesting too deep to check")
    text, scripts, unquoted = strip_heredocs(command)
    for script in scripts:
        check_command(script, cwd, depth + 1, state)
    for body in unquoted:
        for inner in substitutions(body, in_double=True):
            check_command(inner, cwd, depth + 1, state)
    for inner in substitutions(text):
        check_command(inner, cwd, depth + 1, state)
    text = FD_RE.sub("", text)  # file-descriptor numbers that touch a redirection (2>&1)
    lexer = shlex.shlex(text.replace("\n", " ; "), posix=True, punctuation_chars=True)
    lexer.whitespace_split = True
    for raw, here in split_commands(list(lexer)):
        cmd, via_xargs = unwrap(raw)
        if not cmd:
            continue
        name, args = os.path.basename(cmd[0]), cmd[1:]
        if name in SHELLS or name == "script":
            script = shell_script(args)
            if script:
                check_command(script, cwd, depth + 1, state)
            for h in (here if name in SHELLS else []):
                check_command(h, cwd, depth + 1, state)
        elif name == "eval":
            check_command(" ".join(args), cwd, depth + 1, state)
        elif name == "git":
            check_git(args, cwd, via_xargs, state)
        elif name.startswith("git-filter-"):
            raise Blocked(name)
        elif name in CONTAINER:
            check_container(name, args)
        elif name == "dotnet":
            check_dotnet(args)
        elif name == "dotnet-ef":
            check_dotnet(["ef"] + args)
        elif name == "gh":
            check_gh(args, state)
        elif name == "cd":
            target = os.path.expanduser(os.path.expandvars(args[0])) if args else "~"
            if target == "-" or "$" in target or state.get("cwd") is None:
                state["cwd"] = None  # unknown from here on
            else:
                state["cwd"] = os.path.normpath(os.path.join(state["cwd"],
                                                             os.path.expanduser(target)))


def main():
    try:
        data = json.load(sys.stdin)
    except ValueError:
        print("guard_bash: hook input is not valid JSON; blocking (fail closed).", file=sys.stderr)
        return 2
    if data.get("tool_name") != "Bash":
        return 0
    command = (data.get("tool_input") or {}).get("command") or ""
    cwd = data.get("cwd") or os.getcwd()
    try:
        try:
            check_command(command, cwd)
        except ValueError:
            for pattern, reason in FALLBACK:
                if re.search(pattern, command):
                    raise Blocked(f"{reason} (command could not be parsed)")
    except Blocked as b:
        print(f"Blocked by .claude/hooks/guard_bash.py: {b}. This repository forbids it for agents "
              "(AGENTS.md hard guardrails, ADR-0006). Ask the owner to run it if it is really "
              "needed.", file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main())
