import json
import os
from pathlib import Path
import subprocess
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

from studio.extron import export

HERE = Path(__file__).resolve().parents[1]


class BridgeTests(unittest.TestCase):
    def setUp(self):
        directory = TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.output = Path(directory.name) / "Home.gdl"

    def test_existing_project(self):
        self.output.write_bytes(b"original")
        with self.assertRaises(FileExistsError):
            export.convert({}, self.output)
        self.assertEqual(self.output.read_bytes(), b"original")

    @patch.object(export, "exporter", return_value=("cli", "registry"))
    @patch.object(export.subprocess, "run")
    def test_reject_unconfirmed_output(self, run, _):
        def fake_cli(command, **kwargs):
            Path(command[4]).write_bytes(b"unverified")
            return subprocess.CompletedProcess(command, 0, json.dumps(report))

        run.side_effect = fake_cli
        for checks in ("0/0 passed", "70/71 passed", "71/71 passed"):
            report = dict(Contract="exui/5", Profile="test", checks=checks, OutputSha256="wrong")
            with self.assertRaises(ValueError):
                export.convert({"manifest": {"profile": "test"}, "screen": {}}, self.output)
            self.assertEqual(list(self.output.parent.iterdir()), [])

    @unittest.skipUnless(os.getenv("EXTRON_TEST_CLI") == "1", "requires local CLI and donor")
    def test_reference_pair(self):
        doc = json.loads((HERE / "home.json").read_text())
        for revision, digest in [
            ("A", "9A01A4ABA2879C7E30514F232E4895E8308113290A95E94CE9B6B97B6DBEAB8E"),
            ("B", "1F7E9B6684D97083AAE84F32837BF6D83A2A2311B8D28F06CB6B42A1562F375C"),
        ]:
            if revision == "B":
                doc["layers"][2]["states"]["feedback"].update(text="Audio Muted", fill="#B23952")
            source = self.output.parent / "project.json"
            source.write_text(json.dumps(doc))
            package = subprocess.check_output(["node", HERE / "prepare.mjs", source])
            result = export.convert(json.loads(package), self.output.with_stem(revision))
            self.assertEqual(result["checks"], "71/71 passed")
            self.assertEqual(result["OutputSha256"], digest)
