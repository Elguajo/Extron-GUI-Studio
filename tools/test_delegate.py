"""Offline checks for the OpenCode delegation helper. Run with python tools/test_delegate.py."""

import json
import unittest
from unittest.mock import patch

import delegate


def rule(action, effect, resource="*"):
    return {"action": action, "resource": resource, "effect": effect}


class DelegateTests(unittest.TestCase):
    def test_reader_config_is_read_only(self):
        text = (delegate.ROOT / "opencode.jsonc").read_text(encoding="utf-8")
        body = "\n".join(line for line in text.splitlines() if not line.strip().startswith("//"))
        rules = json.loads(body)["agents"]["reader"]["permissions"]
        self.assertEqual(delegate.permission_problems(rules), [])

    def test_opencode_defaults_then_project_rules_pass(self):
        defaults = [rule("*", "allow"), rule("read", "ask", "*.env")]
        project = [rule("*", "deny"), rule("read", "allow"), rule("grep", "allow"), rule("glob", "allow")]
        appended = [rule("browser", "deny"), rule("skill", "deny", "browser")]
        self.assertEqual(delegate.permission_problems(defaults + project + appended), [])

    def test_missing_deny_all_or_later_allow_refused(self):
        self.assertTrue(delegate.permission_problems([rule("read", "allow")]))
        for unsafe in ("edit", "shell", "webfetch", "subagent", "*"):
            with self.subTest(unsafe=unsafe):
                problems = delegate.permission_problems([rule("*", "deny"), rule(unsafe, "allow", "git *")])
                self.assertEqual(len(problems), 1)
        self.assertTrue(delegate.permission_problems([rule("*", "deny"), rule("shell", "ask")]))

    def test_parse_events(self):
        lines = [
            "noise before json",
            json.dumps({"type": "step_start", "sessionID": "ses_1"}),
            json.dumps({"type": "tool_use", "part": {"tool": "read", "state": {
                "status": "completed", "input": {"path": "docs/CURRENT.md"}}}}),
            json.dumps({"type": "step_finish", "part": {"tokens": {"input": 10, "output": 2}}}),
            json.dumps({"type": "text", "part": {"text": " Answer docs/CURRENT.md:1 "}}),
            json.dumps({"type": "step_finish", "part": {"tokens": {"input": 5, "output": 3}}}),
            json.dumps({"type": "session_error", "error": {"message": "boom"}}),
        ]
        result = delegate.parse_events(lines)
        self.assertEqual(result["session"], "ses_1")
        self.assertEqual(result["text"], "Answer docs/CURRENT.md:1")
        self.assertEqual(result["tokens"], {"input": 15, "output": 5})
        self.assertEqual(delegate.tool_summary(result["tools"]), "read docs/CURRENT.md")
        self.assertEqual(len(result["errors"]), 1)

    def test_script_shim_replaced_by_native_binary(self):
        with patch.dict(delegate.os.environ, {"OPENCODE_BIN": r"C:\nowhere\opencode.cmd"}):
            with self.assertRaisesRegex(ValueError, "OPENCODE_BIN"):
                delegate.find_binary()

    def test_hosted_model_refused_before_anything_runs(self):
        argv = ["delegate.py", "--brief", "x", "--model", "opencode/big-pickle"]
        with patch.object(delegate.sys, "argv", argv), patch.object(delegate, "find_binary") as find:
            with self.assertRaises(SystemExit):
                delegate.main()
            find.assert_not_called()

    def test_skill_copies_match(self):
        codex = delegate.ROOT / ".agents/skills/studio-delegate/SKILL.md"
        claude = delegate.ROOT / ".claude/skills/studio-delegate/SKILL.md"
        self.assertEqual(codex.read_bytes(), claude.read_bytes())


if __name__ == "__main__":
    unittest.main()
