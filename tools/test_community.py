"""Offline checks for the community helper. Run with python tools/test_community.py."""

import unittest
from unittest.mock import patch

import community


class CommunityTests(unittest.TestCase):
    def test_fixed_sources(self):
        docs = community.sources("issue")
        self.assertEqual(set(docs), {"COMMUNITY.md", "ROADMAP.md"})
        self.assertIn("Home", docs["ROADMAP.md"])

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
        self.assertEqual(facts.count("unavailable"), 3)
        self.assertIn("merged pull requests:", facts)

    def test_redirect_rejected(self):
        with self.assertRaises(ValueError):
            community.LocalOnly().redirect_request(None, None, 302, "", {}, "https://example.org")


if __name__ == "__main__":
    unittest.main()
