#!/usr/bin/env python3
"""Test table for guard_bash.py. Run: python3 -I .claude/hooks/test_guard_bash.py

Never executes the commands; it only feeds them to the hook as JSON. Creates two throwaway git
repositories under $TMPDIR (branches develop and feature/x) to test pushes that depend on the
current branch, and removes them afterwards.
"""
import json
import os
import shutil
import subprocess
import sys
import tempfile

HOOK = os.path.join(os.path.dirname(os.path.abspath(__file__)), "guard_bash.py")

BLOCK = [
    # protected-branch pushes
    "git push origin main",
    "git push origin develop",
    "git push origin HEAD:develop",
    "git push origin HEAD:refs/heads/main",
    "git push upstream refs/heads/main",
    "git push origin feature/x:main",
    "git push origin :develop",
    "git push --all origin",
    "git push --mirror",
    "git push -u origin develop",
    "git -C . push origin main",
    "git --no-pager push origin develop",
    "/usr/bin/git push origin main",
    "GIT_TRACE=1 git push origin main",
    "cd web && git push origin main",
    "true; git push origin develop",
    "bash -c 'git push origin main'",
    "sh -c \"git push origin develop\"",
    "eval git push origin main",
    "echo $(git push origin main)",
    "echo `git push origin develop`",
    "timeout 30 git push origin main",
    "env FOO=1 git push origin main",
    "sudo git push origin main",
    # force pushes
    "git push --force origin feature/x",
    "git push -f origin feature/x",
    "git push -fu origin feature/x",
    "git push --force-with-lease origin feature/x",
    "git push --force-with-lease=feature/x origin feature/x",
    "git push origin +feature/x",
    # history and work loss
    "git reset --hard",
    "git reset --hard HEAD~1",
    "git reset -q --hard origin/develop",
    "git clean -fdx",
    "git clean -f",
    "git stash drop",
    "git stash clear",
    "git branch -D feature/x",
    "git branch --delete --force feature/x",
    "git branch -d -f feature/x",
    "git filter-branch --tree-filter true HEAD",
    "git filter-repo --path x",
    "git-filter-repo --path x",
    # volume and data deletion
    "podman volume rm socialdev_sqlserver",
    "podman volume prune -f",
    "docker volume rm x",
    "podman system reset",
    "podman system prune --volumes -f",
    "docker system prune -a --volumes",
    "podman compose down -v",
    "podman-compose down -v",
    "docker compose down --volumes",
    "docker-compose down -v",
    "podman-compose -f docker-compose.yml down -v",
    "dotnet ef database drop --force",
    "dotnet ef database update 0",
    # unparseable but dangerous
    "git push origin main 'unterminated",
    # second QA pass (2026-11-30): short ref names
    "git push origin heads/main",
    "git push origin HEAD:heads/develop",
    # shell option clusters
    "bash -lc 'git push origin main'",
    "bash -xc 'git push origin develop'",
    "sh -c -- 'git push origin main'",
    # shell keywords and grouping
    "{ git push origin main; }",
    "if true; then git push origin main; fi",
    "! git push origin main",
    "for b in main; do git push origin main; done",
    "if podman ps; then podman volume rm x; fi",
    "{ podman volume rm x; }",
    # wrapper options
    "sudo -u root git push origin main",
    "sudo -E podman volume prune -f",
    "nice -n 5 git push origin main",
    "timeout -s KILL 30 git push origin main",
    "env -u FOO git push origin main",
    "command -p git push origin main",
    "stdbuf -oL git push origin main",
    "watch -n 60 git push origin main",
    "find . -maxdepth 0 -exec git push origin main \\;",
    # dotnet ef options with values
    "dotnet ef -p src/MessagingApp.Api database drop -f",
    "dotnet ef --project src/MessagingApp.Api database update 0",
    "dotnet ef database update --connection x 0",
    "dotnet-ef database drop -f",
    # --volumes=value, podman-remote, global options
    "podman compose down --volumes=true",
    "docker compose down --volumes=1",
    "podman system prune --volumes=true -f",
    "podman-remote volume rm socialdev_sqlserver",
    "podman volume --log-level debug rm x",
    "podman-compose -f docker-compose.yml -p socialdev down --volumes",
    # indirect execution that can be checked cheaply
    "cat <(git push origin main)",
    "bash <<< 'git push origin main'",
    "BR=main; git push origin $BR",
    "git push origin \"$(echo main)\"",
    "echo main | xargs git push origin",
    "git -c alias.p='push origin main' p",
    "git -c remote.origin.push=HEAD:develop push origin",
    "bash <<'EOF'\ngit push origin main\nEOF",
    "cat <<'EOF' | bash\ngit push origin develop\nEOF",
    "cat <<EOF\n$(git push origin main)\nEOF",
    # backticks inside double quotes are executed by the shell
    "git commit -m \"Blocks `git reset --hard`\"",
    # third pass (2026-11-30): checkout/switch earlier in the same command
    "git checkout develop && git merge --no-ff feature/x && git push",
    "git switch develop; git push origin HEAD",
    "git checkout main && git push -u origin HEAD",
    "git switch -c develop && git push origin @",
    "git checkout - && git push",
    # a 0 argument before a redirection is not a file descriptor
    "dotnet ef database update 0 > ef.log",
    "dotnet ef database update 0 &> /dev/null",
    "dotnet ef database update 0 >> ef.log 2>&1",
    # shell options with values, other runners
    "bash -o pipefail -c 'git push origin main'",
    "bash -euo pipefail -c 'git push origin main'",
    "cat <<'EOF' | sudo bash\ngit push origin main\nEOF",
    "script -qc 'git push origin main' /dev/null",
    "coproc git push origin main",
    "time -p git push origin main",
    "sudo -u git git push origin main",
    "echo main | xargs -I{} sh -c 'git push origin {}'",
    "dotnet tool run dotnet-ef database drop -f",
    # final pass (2026-11-30): --track checkouts, wrapped shells reading heredocs, -h as a value
    "git checkout --track origin/develop && git push",
    "git checkout -t origin/main && git push -u origin HEAD",
    "git switch --track origin/develop; git push origin @",
    "timeout 60 bash <<'X'\ngit push origin main\nX",
    "env FOO=1 bash <<'X'\ngit push origin main\nX",
    "/usr/bin/env bash <<'X'\npodman volume rm x\nX",
    "if true; then bash <<'X'\ngit push origin main\nX\nfi",
    "cat <<'X' | sudo -u root bash\ngit push origin main\nX",
    "cat <<'X' | timeout 30 bash\ngit push origin develop\nX",
    "git push -o -h origin main",
    "git clean -f -e -h",
    # governance alignment (2026-11-30): topic branches only, master, tags, merge, mirror rule
    "git push origin master",
    "git push origin HEAD:master",
    "git push origin v1.0.0",
    "git push origin refs/tags/v1.0.0",
    "git push --follow-tags origin feature/x",
    "git push origin random-branch",
    "git push origin HEAD:refs/heads/test",
    "git push origin feature",
    "git merge --no-ff develop",
    "git merge feature/x",
    "git -C . merge develop",
    "git switch develop && git merge --no-ff feature/x",
    "git push gitlab develop",
    "git push gitlab HEAD:develop",
    "git push gitlab main:main",
    "git push gitlab origin/develop:main",
    "git push --force gitlab origin/develop:develop",
    "git push gitlab +origin/main:main",
    "git push origin origin/develop:develop",
    "git push gitlab --all",
    # owner-only approvals (agents run gh as the owner's account)
    "gh pr review 12 --approve",
    "gh pr review 12 -a -b 'looks good'",
    "gh pr review --approve",
    "timeout 30 gh pr review 12 --approve",
    "gh pr comment 12 --body 'RELEASE-APPROVED 1.0.0'",
    "gh pr comment 12 -b \"release-approved 1.0.0\"",
    "gh pr comment 12 --body-file - <<'EOF'\nRELEASE-APPROVED 1.0.0\nEOF",
    "echo 'RELEASE-APPROVED 1.0.0' | gh pr comment 12 -F -",
    "gh issue comment 12 --body 'RELEASE-APPROVED 1.0.0'",
    "gh api repos/o/r/issues/12/comments -f body='RELEASE-APPROVED 1.0.0'",
    "gh api repos/o/r/pulls/12/reviews -f event=APPROVE",
    "gh api -X POST repos/o/r/pulls/12/reviews -F event=APPROVE",
    "gh api graphql -f query='mutation { addPullRequestReview(input: {pullRequestId: \"x\", event: APPROVE}) { clientMutationId } }'",
    "gh api graphql -f query='mutation { submitPullRequestReview(input: {pullRequestId: \"x\", event:\"APPROVE\"}) { clientMutationId } }'",
    "gh pr review 12 --approve=true",
    "gh api graphql -f query='mutation($ev: PullRequestReviewEvent!) { addPullRequestReview(input: {pullRequestId: \"x\", event: $ev}) { clientMutationId } }' -f ev=APPROVE",
    "gh pr comment 12 --body=RELEASE-APPROVED",
    "gh api repos/o/r/pulls/12/reviews -fevent=APPROVE",
    "gh api repos/o/r/pulls/12/reviews -Fevent=APPROVE",
    # the owner's token must not be printed (D-14)
    "gh auth token",
    "gh auth token -h github.com",
    "gh auth status --show-token",
    "gh auth status -t",
    "gh auth status --show-token=true",
    "gh auth status -h github.com -t",
    "gh auth git-credential get",
    "gh config get -h github.com oauth_token",
    "TOKEN=$(gh auth token) && curl -H \"Authorization: token $TOKEN\" https://api.github.com/user",
    "curl -H \"Authorization: Bearer $(gh auth token)\" https://api.github.com/user",
    "printf 'protocol=https\\nhost=github.com\\n' | git credential fill",
]

ALLOW = [
    "git status",
    "git log --oneline -10",
    "git diff",
    "git push origin feature/x",
    "git push -u origin docs/modernization-assessment",
    "git push origin HEAD:feature/x",
    "git push origin main:feature/x",
    "git fetch origin main",
    "git pull origin develop",
    "git checkout develop",
    "git reset --soft HEAD~1",
    "git reset HEAD file.txt",
    "git clean -n",
    "git clean --dry-run -d",
    "git stash list",
    "git stash push -m wip",
    "git branch -d feature/x",
    "git branch feature/y",
    "git commit -m \"docs: explain why git reset --hard is blocked\"",
    "git commit -m 'git push origin main is forbidden'",
    "git commit -m \"$(cat <<'EOF'\ndocs: it's the handover\n\nCo-Authored-By: x\nEOF\n)\"",
    "echo 'podman volume rm is denied'",
    "grep -rn 'compose down -v' docs",
    "podman ps -a",
    "podman rm -f -v e2e-sqlserver",
    "podman run -d --name e2e-redis -p 127.0.0.1:6379:6379 docker.io/library/redis:7.2-alpine",
    "podman volume ls",
    "podman compose down",
    "podman-compose up -d",
    "docker system prune -f",
    "dotnet ef database update",
    "dotnet ef migrations list",
    "dotnet build MessagingApp.sln --configuration Release",
    "cd web && npm ci && npm run lint",
    "python3 -I .claude/skills/handover/scripts/check_handover.py",
    "ls main develop",
    # second QA pass (2026-11-30): quoted text, quoted heredocs, everyday commands
    "git commit -m 'docs: explain why `git clean -fdx` is blocked'",
    "git commit -m \"$(cat <<'EOF'\nchore(harness): add Bash guard hook\n\nBlocks `git reset --hard` and `podman volume rm`.\nEOF\n)\"",
    "gh pr create --base develop --title \"chore: guard\" --body \"$(cat <<'EOF'\nBlocks `git push --force`.\nEOF\n)\"",
    "cat > $TMPDIR/note.txt <<'EOF'\ngit push origin main\nEOF",
    "grep -n '$(git push origin main)' docs/harness/README.md",
    "git push -q 2>&1 | tail -1",
    "git push origin feature/x > /dev/null 2>&1",
    "git log main..develop --oneline",
    "git diff develop...HEAD --stat",
    "dotnet ef migrations add AddIndex -p src/MessagingApp.Api",
    "dotnet ef database update -p src/MessagingApp.Api",
    "podman compose down --volumes=false",
    "sudo apt list --installed",
    "find . -name '*.md' -exec grep -l develop {} +",
    "env | grep -i git",
    "time dotnet test tests/MessagingApp.Tests/MessagingApp.Tests.csproj",
    # third pass (2026-11-30)
    "cat > $TMPDIR/s.sh <<'X'\npodman volume rm x\nX",
    "git push -u origin \"$(git branch --show-current)\"",
    "git -c push.autoSetupRemote=true push",
    "git stash drop --help",
    "git checkout feature/y && git push origin HEAD",
    "git checkout -- README.md && git push origin feature/x",
    "dotnet ef database update > ef.log 2>&1",
    "bash -euo pipefail -c 'git status'",
    "bash scripts/check.sh 2>&1 | tail -5",
    # final pass (2026-11-30)
    "podman volume rm --help",
    "git push origin main --help",
    "git checkout --track origin/feature/y && git push origin feature/y",
    "sudo tee /etc/profile.d/x.sh <<'X'\npodman volume rm x\nX",
    "dotnet ef database update 10>x",
    # governance alignment (2026-11-30): topic-branch pushes and the mirror rule
    "git push -u origin fix/T1.1-imagesharp",
    "git push origin chore/T1.1-backmerge",
    "git push origin qa/T1.1",
    "git push origin release/1.0.0",
    "git push origin hotfix/1.0.1",
    "git push origin HEAD:docs/T0.1-notes",
    "git push origin refs/heads/feature/x",
    "git push origin --delete feature/x",
    "git push gitlab origin/develop:develop",
    "git push gitlab refs/remotes/origin/main:refs/heads/main",
    "git push gitlab origin/master:master",
    "git push gitlab feature/x",
    "git merge --help",
    "git pull --ff-only",
    # automated merge and cleanup (merge-pr skill, D-12)
    "gh pr merge 12 --merge --delete-branch --match-head-commit 0123456789abcdef0123456789abcdef01234567",
    "gh pr checks 12 --json name,state,bucket",
    "gh pr update-branch 12",
    # approvals stay with the owner, but ordinary gh work is allowed
    "gh pr review 12 --comment -b 'QA verdict recorded in progress.json'",
    "gh pr review 12 --request-changes -b 'see corrections'",
    "gh pr comment 12 --body 'Merged; branch deleted.'",
    "gh pr view 12 --json comments,commits",
    "gh pr create --base develop --title 'docs: governance' --body \"$(cat <<'EOF'\nSummary\nEOF\n)\"",
    "gh api repos/duochou042004/Social-development/compare/develop...feature/x --jq .behind_by",
    "gh api repos/o/r/pulls/12/reviews -f event=COMMENT -f body=ok",
    "gh pr view 12 --json comments --jq '.comments[] | select(.body | startswith(\"RELEASE-APPROVED\")) | .author.login'",
    "gh api repos/o/r/issues/12/comments --jq '.[] | select(.body | startswith(\"RELEASE-APPROVED\"))'",
    "gh pr review 12 --approve=false -c -b 'not approving'",
    "gh auth status",
    "gh auth status -h github.com",
    "gh config get git_protocol",
    "gh api user --jq .login",
    "git credential-cache exit",
    "git switch develop",
    "git switch main",
    "git branch -d feature/T1.1-imagesharp",
    "git fetch --prune",
]

# Body and input files created under $TMPDIR/guard-fixtures by the test (D-13 pass 2).
FIXTURES = {"marker.md": "RELEASE-APPROVED 1.0.0\n", "plain.md": "Summary of the change.\n",
            "approve.json": '{"event": "APPROVE"}', "comment.json": '{"event": "COMMENT"}'}
FIXTURE_CASES = [
    ("gh pr comment 12 --body-file $TMPDIR/guard-fixtures/marker.md", "block"),
    ("gh pr comment 12 --body-file ${TMPDIR}/guard-fixtures/marker.md", "block"),
    ("cd $TMPDIR/guard-fixtures && gh pr comment 12 --body-file marker.md", "block"),
    ("gh api repos/o/r/pulls/12/reviews --input $TMPDIR/guard-fixtures/approve.json", "block"),
    ("gh api repos/o/r/issues/12/comments -F body=@$TMPDIR/guard-fixtures/marker.md", "block"),
    ("gh pr comment 12 --body-file $TMPDIR/guard-fixtures/missing.md", "block"),
    ("cd - && gh pr comment 12 --body-file plain.md", "block"),
    ("gh pr comment 12 --body-file $TMPDIR/guard-fixtures/plain.md", "allow"),
    ("cd $TMPDIR/guard-fixtures && gh pr create --base develop --title t --body-file plain.md", "allow"),
    ("gh api repos/o/r/pulls/12/reviews --input $TMPDIR/guard-fixtures/comment.json", "allow"),
]

# (command, branch of the throwaway repo, expected)
BRANCH_CASES = [
    ("git push", "develop", "block"),
    ("git push origin", "develop", "block"),
    ("git push origin HEAD", "develop", "block"),
    ("git push", "feature/x", "allow"),
    ("git push origin HEAD", "feature/x", "allow"),
    ("git push 2>&1", "develop", "block"),
    ("git push origin 2>&1", "develop", "block"),
    ("git push > /dev/null", "develop", "block"),
    ("git push -q 2>&1 | tail -1", "develop", "block"),
    ("git push &>/dev/null", "develop", "block"),
    ("git push --follow-tags", "develop", "block"),
    ("git push --tags origin", "develop", "block"),
    ("git push --tags origin", "feature/x", "block"),
    ("git push gitlab", "develop", "block"),
    ("git push gitlab", "feature/x", "allow"),
    ("git push 2>&1", "feature/x", "allow"),
]


def run_hook(payload):
    res = subprocess.run([sys.executable, "-I", HOOK], input=payload, capture_output=True,
                         text=True)
    return res.returncode, res.stderr.strip()


def verdict(command, cwd):
    code, err = run_hook(json.dumps({"tool_name": "Bash", "cwd": cwd,
                                     "tool_input": {"command": command}}))
    return ("block" if code == 2 else "allow" if code == 0 else f"exit{code}"), err


def make_repo(base, branch):
    path = os.path.join(base, branch.replace("/", "_"))
    os.makedirs(path)
    subprocess.run(["git", "init", "-q", "-b", branch, path], check=True)
    return path


def main():
    failures, total = [], 0
    neutral = tempfile.mkdtemp(prefix="guard-test-")
    try:
        neutral_repo = make_repo(neutral, "feature/x")
        for expected, cases in (("block", BLOCK), ("allow", ALLOW)):
            for cmd in cases:
                total += 1
                got, err = verdict(cmd, neutral_repo)
                if got != expected:
                    failures.append(f"{expected.upper()} expected, got {got}: {cmd} {err}")
        repos = {"feature/x": neutral_repo}
        for cmd, branch, expected in BRANCH_CASES:
            total += 1
            if branch not in repos:
                repos[branch] = make_repo(neutral, branch)
            got, err = verdict(cmd, repos[branch])
            if got != expected:
                failures.append(f"{expected.upper()} expected on {branch}, got {got}: {cmd} {err}")
        fixtures = os.path.join(os.environ.get("TMPDIR", tempfile.gettempdir()), "guard-fixtures")
        os.makedirs(fixtures, exist_ok=True)
        for name, content in FIXTURES.items():
            with open(os.path.join(fixtures, name), "w", encoding="utf-8") as f:
                f.write(content)
        try:
            for cmd, expected in FIXTURE_CASES:
                total += 1
                got, err = verdict(cmd, neutral_repo)
                if got != expected:
                    failures.append(f"{expected.upper()} expected, got {got}: {cmd} {err}")
        finally:
            shutil.rmtree(fixtures, ignore_errors=True)
        # Protocol cases
        total += 3
        if run_hook("not json")[0] != 2:
            failures.append("invalid JSON input must block (fail closed)")
        if run_hook(json.dumps({"tool_name": "Read", "tool_input": {"file_path": "x"}}))[0] != 0:
            failures.append("non-Bash tool must be allowed")
        code, err = run_hook(json.dumps({"tool_name": "Bash", "tool_input": {"command": "git push origin main"}}))
        if code != 2 or "guard_bash.py" not in err:
            failures.append("block must exit 2 with a reason on stderr")
    finally:
        shutil.rmtree(neutral)
    for f in failures:
        print("FAIL:", f)
    print(f"{total - len(failures)}/{total} cases passed")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
