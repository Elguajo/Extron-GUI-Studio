"""Offline context CLI checks. Run with python tools/test_context.py."""

from contextlib import redirect_stderr, redirect_stdout
import io
from pathlib import Path
import tempfile
import unittest

import context


class ContextTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name).resolve()
        for relative in context.CONTEXT_FILES:
            self.write(relative, "# Context\n")
        self.write(context.STRUCTURE, "### spacing\nInstructions\n")

    def write(self, relative, content):
        path = self.root / relative
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(content, encoding="utf-8")

    def run_cli(self, *args):
        stdout, stderr = io.StringIO(), io.StringIO()
        with redirect_stdout(stdout), redirect_stderr(stderr):
            result = context.main(args, self.root)
        return result, stdout.getvalue(), stderr.getvalue()

    def test_current_reads_exact_card(self):
        self.write(context.CURRENT, "# Задача\n\nДействие → результат\n")
        self.assertEqual(self.run_cli("current"), (0, "# Задача\n\nДействие → результат\n", ""))

    def test_features_are_discovered_from_map_and_section_stops_at_boundary(self):
        self.write(context.STRUCTURE, """# Map
## Features
### spacing

Spacing instructions.
```md
### fake
```
#### Details
Nested detail.

### resize
Resize instructions.
### another-feature
More detail.
## Other information
Not part of another-feature.
""")
        self.assertEqual(self.run_cli("list"), (0, "spacing\nresize\nanother-feature\n", ""))
        result, output, error = self.run_cli("feature", "spacing")
        self.assertEqual((result, error), (0, ""))
        self.assertIn("Nested detail.", output)
        self.assertIn("### fake", output)
        self.assertNotIn("Resize instructions.", output)
        self.assertEqual(self.run_cli("feature", "another-feature"), (0, "### another-feature\nMore detail.\n", ""))

    def test_unknown_feature_and_missing_map_fail(self):
        result, output, error = self.run_cli("feature", "missing")
        self.assertEqual((result, output), (1, ""))
        self.assertIn("Unknown feature: missing", error)
        (self.root / context.STRUCTURE).unlink()
        result, output, error = self.run_cli("list")
        self.assertEqual((result, output), (1, ""))
        self.assertIn("PROJECT_STRUCTURE.md", error)

    def test_duplicate_feature_slug_fails(self):
        self.write(context.STRUCTURE, "### try\nFirst\n### try\nSecond\n")
        result, output, error = self.run_cli("feature", "try")
        self.assertEqual((result, output), (1, ""))
        self.assertIn("Duplicate feature slug: try", error)
        result, output, error = self.run_cli("check")
        self.assertEqual((result, output), (1, ""))
        self.assertIn("Duplicate feature slug: try", error)

    def test_empty_feature_map_fails(self):
        self.write(context.STRUCTURE, "# Empty map\n")
        for command in ("list", "check"):
            result, output, error = self.run_cli(command)
            self.assertEqual((result, output), (1, ""))
            self.assertIn("No feature sections found", error)

    def test_valid_links_to_files_directories_and_anchors(self):
        self.write("docs/Guide (RU).md", """# 05. Этап · Правка
## Repeat
## Repeat
<a id="container"></a>
""")
        self.write("desktop/Core/Example.cs", "// Example")
        self.write(context.CURRENT, """# Текущая задача
[Heading](Guide%20%28RU%29.md#05-этап--правка)
[Repeated](<Guide (RU).md#repeat-1>)
[Explicit](<Guide (RU).md#container> "Title")
[Local](#текущая-задача)
[Code](../desktop/Core/Example.cs#L1)
[Directory](../desktop/Core/)
[Online](https://example.com/missing)
[Protocol-relative](//example.com/missing)
[Mail](mailto:user@example.com)
[Reference]: <Guide (RU).md#repeat>
`[Example](nonexistent.md)`
```md
[Example](nonexistent.md)
```
""")
        self.assertEqual(self.run_cli("check"), (0, "Context links OK (6 files).\n", ""))

    def test_broken_links_report_file_and_line_for_every_context_file(self):
        for relative in context.CONTEXT_FILES:
            self.write(relative, "# Actual heading\n[Broken](missing.md)\n[Old](#old-heading)\n")
        result, output, error = self.run_cli("check")
        self.assertEqual((result, output), (1, ""))
        for relative in context.CONTEXT_FILES:
            self.assertIn(f"{relative.as_posix()}:2: missing target: missing.md", error)
            self.assertIn(f"{relative.as_posix()}:3: missing anchor: #old-heading", error)

    def test_missing_context_file_and_link_leaving_repository_fail(self):
        relative = context.CONTEXT_FILES[-1]
        (self.root / relative).unlink()
        self.write(context.CURRENT, "[Outside](../../outside.md)\n")
        result, output, error = self.run_cli("check")
        self.assertEqual((result, output), (1, ""))
        self.assertIn(f"{relative.as_posix()}: missing context file", error)
        self.assertIn("docs/CURRENT.md:1: link leaves repository: ../../outside.md", error)


if __name__ == "__main__":
    unittest.main()
