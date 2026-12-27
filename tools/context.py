"""Read the project's context and check its local Markdown links (Python 3.10+)."""

import argparse
import html
from pathlib import Path
import re
import sys
import unicodedata
from urllib.parse import unquote, urlsplit


ROOT = Path(__file__).resolve().parents[1]
CURRENT = Path("docs/CURRENT.md")
STRUCTURE = Path("docs/development/PROJECT_STRUCTURE.md")
CONTEXT_FILES = (
    CURRENT,
    STRUCTURE,
    Path("docs/development/DECISIONS.md"),
    Path("desktop/Core/AGENTS.md"),
    Path("desktop/Canvas/AGENTS.md"),
    Path("integrations/extron/Export/AGENTS.md"),
)
HEADING = re.compile(r"^ {0,3}(#{1,6})\s+(.+?)\s*#*\s*$")
FENCE = re.compile(r"^ {0,3}(`{3,}|~{3,})")
FEATURE = re.compile(r"[a-z0-9]+(?:[-_][a-z0-9]+)*")
# Inline Markdown links/images and reference definitions used in project guides.
DESTINATION = r'<([^>]+)>|((?:[^\s()\\]|\\.|\([^()]*\))+)'
LINK = re.compile(r"\]\(\s*(?:" + DESTINATION + r")(?:\s+['\"].*?['\"])?\s*\)")
REFERENCE = re.compile(r"^ {0,3}\[[^\]]+\]:\s*(?:" + DESTINATION + r")")
EXPLICIT_ANCHOR = re.compile(r"<a\b[^>]*\b(?:id|name)\s*=\s*['\"]([^'\"]+)['\"]", re.I)


def read(path):
    return path.read_text(encoding="utf-8-sig")


def markdown_lines(markdown):
    """Yield numbered lines of Markdown outside fenced examples."""
    fence = None
    for number, line in enumerate(markdown.splitlines(), 1):
        match = FENCE.match(line)
        if fence is not None:
            if match and match[1][0] == fence[0] and len(match[1]) >= len(fence):
                if not line[match.end():].strip():
                    fence = None
            continue
        if match:
            fence = match[1]
            continue
        yield number, line


def headings(markdown):
    for number, line in markdown_lines(markdown):
        match = HEADING.match(line)
        if match:
            yield number, len(match[1]), match[2]


def feature_sections(markdown):
    """Third-level headings with a slug identify feature sections."""
    lines = markdown.splitlines()
    sections = {}
    boundaries = [(line, level, title) for line, level, title in headings(markdown) if level <= 3]
    for index, (line, level, title) in enumerate(boundaries):
        if level == 3 and FEATURE.fullmatch(title):
            if title in sections:
                raise ValueError(f"Duplicate feature slug: {title}")
            end = boundaries[index + 1][0] - 1 if index + 1 < len(boundaries) else len(lines)
            sections[title] = "\n".join(lines[line - 1:end]).rstrip()
    if not sections:
        raise ValueError("No feature sections found")
    return sections


def heading_slug(title):
    """GitHub-style anchors for ordinary headings, including Cyrillic."""
    title = re.sub(r"!?\[([^\]]+)\]\([^)]*\)", r"\1", title)
    title = html.unescape(re.sub(r"<[^>]*>", "", title)).lower()
    title = re.sub(r"(?<!\w)_(.+?)_(?!\w)", r"\1", title)
    return "".join("-" if ch.isspace() else ch for ch in title
                   if ch.isspace() or ch in "-_" or unicodedata.category(ch)[0] in "LMN")


def anchors(markdown):
    result = set()
    used_headings = set()
    for _, _, title in headings(markdown):
        base = heading_slug(title)
        slug = base
        suffix = 1
        while slug in used_headings:
            slug = f"{base}-{suffix}"
            suffix += 1
        used_headings.add(slug)
    result.update(used_headings)
    for _, line in markdown_lines(markdown):
        result.update(EXPLICIT_ANCHOR.findall(line))
    return result


def links(markdown):
    for number, line in markdown_lines(markdown):
        # Preserve links whose labels contain code, but skip inline code examples.
        line = re.sub(r"(`+).*?\1", "", line)
        for match in LINK.finditer(line):
            yield number, (match[1] or match[2])
        match = REFERENCE.match(line)
        if match:
            yield number, (match[1] or match[2])


def check_links(root):
    """Report local link and anchor problems with their source file and line."""
    problems = []
    anchor_cache = {}
    for relative in CONTEXT_FILES:
        source = root / relative
        if not source.is_file():
            problems.append(f"{relative.as_posix()}: missing context file")
            continue
        markdown = read(source)
        if relative == STRUCTURE:
            try:
                feature_sections(markdown)
            except ValueError as error:
                problems.append(f"{relative.as_posix()}: {error}")
        for number, destination in links(markdown):
            destination = re.sub(r"\\([()])", r"\1", destination)
            url = urlsplit(destination)
            if url.scheme or url.netloc:
                continue
            path = unquote(url.path)
            target = (source.parent / path).resolve() if path else source.resolve()
            fragment = unquote(url.fragment)
            location = f"{relative.as_posix()}:{number}"
            if not target.is_relative_to(root):
                problems.append(f"{location}: link leaves repository: {destination}")
            elif not target.exists():
                problems.append(f"{location}: missing target: {destination}")
            elif fragment and target.is_file() and target.suffix.lower() == ".md":
                if target not in anchor_cache:
                    anchor_cache[target] = anchors(read(target))
                if fragment not in anchor_cache[target]:
                    problems.append(f"{location}: missing anchor: {destination}")
    return problems


def main(argv=None, root=ROOT):
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("current", help="show the current task")
    feature = commands.add_parser("feature", help="show a feature section from the project map")
    feature.add_argument("slug")
    commands.add_parser("list", help="list available feature slugs")
    commands.add_parser("check", help="verify local links in context documents")
    args = parser.parse_args(argv)
    root = root.resolve()

    try:
        if args.command == "current":
            print(read(root / CURRENT), end="")
        elif args.command == "check":
            problems = check_links(root)
            if problems:
                print("\n".join(problems), file=sys.stderr)
                return 1
            print(f"Context links OK ({len(CONTEXT_FILES)} files).")
        else:
            sections = feature_sections(read(root / STRUCTURE))
            if args.command == "list":
                print("\n".join(sections))
            elif args.slug in sections:
                print(sections[args.slug])
            else:
                print(f"Unknown feature: {args.slug}. Run context.py list for available slugs.", file=sys.stderr)
                return 1
    except (OSError, UnicodeError, ValueError) as error:
        print(f"Context error: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main())
