"""Compare navigation text with a Git revision. Run from the repository root.

uv run --with tiktoken==0.14.0 tools/measure_context.py 3a25acb
"""

import argparse
from pathlib import Path
import subprocess
import sys

import tiktoken


CASES = {
    "spacing": ("Core/Model/Document.cs", "public Document SpaceLayers("),
    "resize": ("Canvas/MoveResizeTool.cs", "public bool Update("),
    "undo": ("Core/Editing/EditHistory.cs", "public bool Undo("),
    "try": ("Core/Editing/EditorSession.cs", "public void StartTry("),
    "sgdl": ("../integrations/extron/Sgdl/SgdlFile.cs", "public static SgdlFile Open("),
}


def read(path, revision):
    if revision:
        data = subprocess.check_output(["git", "show", f"{revision}:{path}"])
        return data.decode("utf-8-sig").replace("\r\n", "\n")
    return Path(path).read_text(encoding="utf-8-sig")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("baseline")
    args = parser.parse_args()
    base = subprocess.check_output(
        ["git", "rev-parse", "--verify", "--end-of-options", args.baseline + "^{commit}"],
        text=True,
    ).strip()
    tracked = set(subprocess.check_output(
        ["git", "ls-tree", "-r", "--name-only", base], encoding="utf-8"
    ).splitlines())
    encoder = tiktoken.get_encoding("o200k_base")

    def count(text):
        return len(encoder.encode_ordinary(text))

    def cost(feature, path, signature, revision):
        # Same destination and source window for both routes. Count each file once.
        lines = read(path, revision).splitlines(keepends=True)
        start, = [i for i, line in enumerate(lines) if signature in line]
        total = count("".join(lines[start:start + 12]))
        for parent in Path(path).parents:
            rules = (parent / "AGENTS.md").as_posix()
            if (rules in tracked if revision else Path(rules).is_file()):
                total += count(read(rules, revision))
        total += count(read("docs/CURRENT.md", revision))
        if revision:
            return total + count(read("docs/development/PROJECT_STRUCTURE.md", revision))
        route = subprocess.check_output(
            [sys.executable, "-X", "utf8", "tools/context.py", "feature", feature],
            encoding="utf-8",
        )
        if signature.split()[-1].rstrip("(") not in route:
            raise ValueError(f"{feature} route does not mention {signature}")
        return total + count(route)

    print("feature   before   after   reduction")
    for feature, (path, signature) in CASES.items():
        before, after = (cost(feature, "desktop/" + path, signature, rev) for rev in (base, None))
        print(f"{feature:8} {before:7} {after:7} {1 - after / before:10.1%}")


if __name__ == "__main__":
    main()
