"""Open Panel 0.1: nothing of a Studio/2 project is lost on the way there and back."""
import copy
import unittest
from pathlib import Path

import open_panel as op

ROOT = Path(__file__).resolve().parent.parent
SAMPLES = [*(ROOT / "editions/ExtronStudio/samples").glob("*.json"), ROOT / "desktop/CoreTests/Versions/audio-studio-2.json"]
EXAMPLES = ROOT / "docs/format"


def by_event(studio):
    """The order of links matters only within one event of one button."""
    studio = copy.deepcopy(studio)
    studio["document"]["links"].sort(key=lambda link: (link["source"], link["event"]))
    return studio


class OpenPanel(unittest.TestCase):
    def test_round_trip(self):
        self.assertGreaterEqual(len(SAMPLES), 3)
        for path in SAMPLES:
            with self.subTest(path.name):
                studio = op.load(path)
                panel = op.to_open(studio)
                self.assertEqual(op.problems(panel), [])
                self.assertEqual(by_event(op.from_open(panel)), by_event(studio))

    def test_rounded_button(self):
        studio = op.load(ROOT / "editions/ExtronStudio/samples/Boardroom.json")
        button = next(layer for layer in studio["document"]["pages"][0]["layers"] if layer["kind"] == "button")
        button["native"] = {"radius": 12}
        self.assertEqual(by_event(op.from_open(op.to_open(studio))), by_event(studio))

    def test_no_vendor_words_outside_targets(self):
        panel = op.to_open(op.load(ROOT / "editions/ExtronStudio/samples/Boardroom.json"))
        del panel["targets"]
        for word in ("extron", "objectId", "controlId", "tlp-"):
            self.assertNotIn(word, op.text(panel))

    def test_half_transparent_color(self):
        self.assertEqual(op.turn("#C0060B14", back=False), "#060B14C0")
        self.assertEqual(op.turn("#060B14C0", back=True), "#C0060B14")

    def test_examples(self):
        self.assertEqual(op.load(EXAMPLES / "boardroom.openpanel.json"), op.to_open(op.load(ROOT / "editions/ExtronStudio/samples/Boardroom.json")))
        self.assertEqual(op.problems(op.load(EXAMPLES / "mute.openpanel.json")), [])

    def test_refuses_what_would_be_lost(self):
        with self.assertRaises(ValueError):
            op.from_open(op.load(EXAMPLES / "mute.openpanel.json"))
        for spoil in (lambda p: p.update(theme="dark"), lambda p: p["targets"].update(other={}),
                      lambda p: p["interactions"][0].update(when="audio.muted"), lambda p: p["interactions"][0]["actions"][0].update(delay=5)):
            panel = op.load(EXAMPLES / "boardroom.openpanel.json")
            spoil(panel)
            with self.assertRaises(ValueError):
                op.from_open(panel)
        with self.assertRaises(ValueError):
            op.to_open({"schema": "extron-studio/3", "document": {}})

    def test_broken_references(self):
        panel = op.load(EXAMPLES / "mute.openpanel.json")
        panel["interactions"][0]["actions"][0]["signal"] = "nothing"
        panel["start"] = "nowhere"
        self.assertEqual(len(op.problems(panel)), 2)

    def test_schema(self):
        try:
            import jsonschema
        except ImportError:
            self.skipTest("jsonschema is not installed")
        schema = op.load(EXAMPLES / "open-panel-0.1.schema.json")
        jsonschema.Draft202012Validator.check_schema(schema)
        validator = jsonschema.Draft202012Validator(schema)
        for path in EXAMPLES.glob("*.openpanel.json"):
            self.assertEqual([e.message for e in validator.iter_errors(op.load(path))], [], path.name)
        broken = op.load(EXAMPLES / "mute.openpanel.json")
        broken["canvas"] = {"width": "1280"}
        self.assertTrue(list(validator.iter_errors(broken)))


if __name__ == "__main__":
    unittest.main()
