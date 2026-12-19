import json
import os
import sys

sys.path.insert(0, os.path.join(os.environ.get("CLAUDE_PROJECT_DIR", "."), "scripts"))
from cs_comments import count_comments

def existing_content(path):
    if not os.path.isfile(path):
        return ""
    with open(path, encoding="utf-8", errors="ignore") as handle:
        return handle.read()


def main():
    payload = json.load(sys.stdin)
    tool_input = payload.get("tool_input", {})
    path = tool_input.get("file_path", "")
    if not path.endswith(".cs"):
        return 0

    if "content" in tool_input:
        before, after = existing_content(path), tool_input["content"]
    else:
        before, after = tool_input.get("old_string", ""), tool_input.get("new_string", "")

    if count_comments(after) > count_comments(before):
        print(
            f"Blocked: {os.path.basename(path)} would gain a comment. "
            "Project rule: no comments in C# code. Express intent through names and structure, then retry without comments.",
            file=sys.stderr,
        )
        return 2
    return 0


sys.exit(main())
