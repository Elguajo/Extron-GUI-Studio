"""Offline checks for the community helper. Run with python tools/test_community.py."""

import unittest
import unittest.mock
from unittest.mock import patch

import community
import ollama_status


class CommunityTests(unittest.TestCase):
    def test_fixed_sources(self):
        docs = community.sources("issue")
        self.assertEqual(set(docs), {"COMMUNITY.md", "ROADMAP.md"})
        self.assertIn("Home", docs["ROADMAP.md"])

    def test_every_document_fits(self):
        for task in ("issue", "release", "roadmap", "blog"):
            with self.subTest(task):
                self.assertTrue(all(community.sources(task).values()))

    def test_part(self):
        text = "# Notes\nintro\n## 0.2 · B\nnew\n### Fixed\nbug\n## 0.1 · A\nold\n"
        self.assertEqual(community.part(text, (community.NEWEST,)), "## 0.2 · B\nnew\n### Fixed\nbug")
        self.assertEqual(community.part(text, ("0.1 · A",)), "## 0.1 · A\nold")
        with self.assertRaisesRegex(ValueError, "No section Gone"):
            community.part(text, ("Gone",))

    def test_week(self):
        log = ("\x012027-01-02 05-141: second\n\ntools/a.py\n\x012027-01-02 05-141: first\n\ntools/b.py\n"
               "\x012027-01-02 05-141: record\n\ndocs/history/05-141.md\ndocs/CURRENT.md\n"
               "\x012027-01-01 No number\n\nREADME.md\n")
        self.assertEqual(community.week(log, 1000).splitlines(), [
            "4 commits, 1 that only change the development history are not listed",
            "2027-01-02", "- 05-141: second; first", "2027-01-01", "- no task: No number"])
        self.assertEqual(community.week("", 100), "0 commits")

    def test_busy_week_fits_and_says_what_is_short(self):
        log = "".join(f"\x012027-01-0{1 + n % 7} 05-{n % 10:03}: change number {n} of a busy week\n\na.py\n" for n in range(600))
        with patch.object(community.subprocess, "check_output", return_value=log), \
             patch.object(community, "github_week", return_value="none"):
            docs = community.sources("weekly")
        text = docs["git log (last seven days)"]
        self.assertLessEqual(sum(map(len, docs.values())), community.LIMIT)
        listed = text.count("change number")
        self.assertEqual(listed + sum(map(int, community.re.findall(r"and (\d+) more", text))), 600)
        self.assertLess(listed, 600)
        with self.assertRaisesRegex(ValueError, "too many tasks"):
            community.week(log, 500)

    def test_remote_or_missing_model_never_gets_prompt(self):
        for models in ([], [{"name": "qwen3:8b", "remote_host": "remote"}]):
            with patch.object(community, "api", return_value={"models": models}) as api:
                with self.assertRaises(ValueError):
                    community.draft("issue", "qwen3:8b", "brief", {})
                api.assert_called_once_with("tags", port=community.DEFAULT_PORT)

    def test_incomplete_output_rejected(self):
        replies = [{"models": [{"name": "local"}]}, {},
                   {"done": True, "done_reason": "length", "message": {"content": "partial"}}]
        with patch.object(community, "api", side_effect=replies) as api:
            with self.assertRaisesRegex(ValueError, "Incomplete"):
                community.draft("issue", "local", "brief", {})
            self.assertNotIn("tools", api.call_args.args[1])

    def test_github_facts_degrade_without_gh(self):
        with patch.object(community.subprocess, "check_output", side_effect=FileNotFoundError("gh")):
            facts = community.github_week("2026-12-13")
        self.assertEqual(facts.count("unavailable"), 4)
        self.assertIn("merged pull requests:", facts)

    def test_skill_copies_match(self):
        codex = community.ROOT / ".agents/skills/studio-community/SKILL.md"
        claude = community.ROOT / ".claude/skills/studio-community/SKILL.md"
        self.assertEqual(codex.read_bytes(), claude.read_bytes())

    def test_status_reports_missing_server_and_model(self):
        with patch.object(ollama_status, "build_opener", side_effect=OSError("refused")):
            ready, line = ollama_status.status()
        self.assertFalse(ready)
        self.assertIn("no answer", line)
        reply = unittest.mock.MagicMock()
        reply.__enter__.return_value = reply
        opener = unittest.mock.MagicMock()
        opener.open.return_value = reply
        with patch.object(ollama_status, "build_opener", return_value=opener), \
             patch.object(ollama_status.json, "load", return_value={"models": [{"name": "llama3:8b"}]}):
            ready, line = ollama_status.status()
        self.assertFalse(ready)
        self.assertIn("qwen3:8b is missing", line)

    def test_redirect_rejected(self):
        with self.assertRaises(ValueError):
            community.LocalOnly().redirect_request(None, None, 302, "", {}, "https://example.org")


if __name__ == "__main__":
    unittest.main()
