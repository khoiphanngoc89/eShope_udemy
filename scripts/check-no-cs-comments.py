import subprocess
import sys

from cs_comments import count_comments


def git(*args):
    result = subprocess.run(["git", *args], capture_output=True, text=True, encoding="utf-8", errors="ignore")
    return result.returncode, result.stdout


def staged_cs_files():
    _, out = git("diff", "--cached", "--name-only", "--diff-filter=ACM", "--", "*.cs")
    return [line for line in out.splitlines() if line]


def main():
    offenders = []
    for path in staged_cs_files():
        _, after = git("show", f":{path}")
        code, before = git("show", f"HEAD:{path}")
        if count_comments(after) > count_comments(before if code == 0 else ""):
            offenders.append(path)

    if offenders:
        print("COMMIT BLOCKED: these files gained comments (project rule: no comments in C#):", file=sys.stderr)
        for path in offenders:
            print(f"  {path}", file=sys.stderr)
        return 1
    return 0


sys.exit(main())
