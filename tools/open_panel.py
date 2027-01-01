"""Open Panel 0.1 (draft, docs/format): convert a Studio/2 project and check a file.

  python tools/open_panel.py to   <in.studio.json> <out.openpanel.json>
  python tools/open_panel.py from <in.openpanel.json> <out.studio.json>
  python tools/open_panel.py check <file.openpanel.json>

An existing output is never overwritten. A project the format cannot carry whole is refused.
"""
import json
import re
import sys
from pathlib import Path

FORMAT, STUDIO, TARGET = "open-panel/0.1", "extron-studio/2", "extron-touchlink"
SIZES = {"tlp-pro-1025m": (1280, 800), "tlp-pro-300m-portrait": (320, 480)}  # editions/ExtronStudio/edition.json
KNOWN = {"press", "release"}, {"navigate", "showPopup", "hidePopup"}
COLORS = {"background", "fill", "textColor", "stroke", "trackColor", "thumbColor"}
TOP = {"format", "requires", "name", "canvas", "start", "screens", "assets", "signals", "interactions", "targets", "extensions"}
RENAME = {"shape": {"fillColor": "fill"}, "slider": {"fillColor": "fill"}}
NATIVE = {"shape": {"shape": "outline", "strokeColor": "stroke", "thickness": "strokeWidth"},
          "slider": {"radius": "trackRadius"}}


def turn(color, back):
    """Studio writes #AARRGGBB, the format #RRGGBBAA."""
    if len(color) != 9:
        return color
    return "#" + color[7:] + color[1:7] if back else "#" + color[3:] + color[1:3]


def paint(node, back):
    if isinstance(node, dict):
        return {k: turn(v, back) if k in COLORS and isinstance(v, str) else paint(v, back) for k, v in node.items()}
    return [paint(v, back) for v in node] if isinstance(node, list) else node


def swap(names):
    return {v: k for k, v in names.items()}


def to_open(studio):
    if studio.get("schema") != STUDIO:
        raise ValueError(f"expected {STUDIO}, not {studio.get('schema')}")
    doc, objects, screens = studio["document"], {}, []

    def screen(role, item):
        page = dict(item["page"])
        key = page.pop("key")
        objects[key] = {"objectId": page.pop("objectId")}
        controls = []
        for layer in item["layers"]:
            layer = dict(layer)
            kind, name = layer.pop("kind"), layer.pop("key")
            objects[name] = {"objectId": layer.pop("objectId"), "controlId": layer.pop("controlId")}
            native = {NATIVE.get(kind, {}).get(k, k): v for k, v in layer.pop("native", {}).items()}
            fields = {RENAME.get(kind, {}).get(k, k): v for k, v in layer.items()}
            if native.keys() & fields.keys():
                raise ValueError(f"{name}: {native.keys() & fields.keys()} is there twice")
            controls.append({"id": name, "type": kind, **fields, **native})
        extra = {"enabled": item["enabled"]} if role == "offline" else {}
        screens.append({"id": key, "role": role, **extra, **page, "controls": controls})

    for item in doc["pages"]:
        screen("page", item)
    for item in doc["popups"]:
        screen("popup", item)
    screen("offline", doc["offline"])
    interactions = {}
    for link in doc["links"]:
        row = interactions.setdefault((link["source"], link["event"]), {"control": link["source"], "event": link["event"], "actions": []})
        row["actions"].append({"id": link["key"], "do": link["action"], "screen": link["target"]})
    width, height = SIZES[doc["profile"]]
    return paint({
        "format": FORMAT, "requires": [], "name": doc["name"], "canvas": {"width": width, "height": height},
        "start": doc["startPage"], "screens": screens,
        "assets": [{"id": r["key"], "file": r["file"], "name": r["resourceName"]} for r in doc["resources"]],
        "signals": [], "interactions": list(interactions.values()),
        "targets": {TARGET: {"profile": doc["profile"], "objects": objects}},
    }, back=False)


def from_open(panel):
    if panel["format"] != FORMAT or panel.get("requires"):
        raise ValueError("a newer format or an unknown required extension")
    target = panel.get("targets", {}).get(TARGET)
    if target is None:
        raise ValueError(f"no {TARGET} target: its Object ID and Control ID are needed for GDL")
    lost = [k for k in ("signals", "extensions") if panel.get(k)] + [k for k in panel["targets"] if k != TARGET]
    lost += list(panel.keys() - TOP) + list(target.keys() - {"profile", "objects"})
    for row in panel["interactions"]:
        lost += list(row.keys() - {"control", "event", "actions"})
        lost += [k for act in row["actions"] for k in act.keys() - {"id", "do", "screen"}]
    for asset in panel["assets"]:
        lost += list(asset.keys() - {"id", "file", "name"})
    if lost or any("bind" in c for s in panel["screens"] for c in s["controls"]):
        raise ValueError(f"Studio/2 cannot hold this yet: {lost or 'bind'}")
    panel, ids, by_role = paint(panel, back=True), target["objects"], {"page": [], "popup": [], "offline": []}
    for item in panel["screens"]:
        layers = []
        for control in item["controls"]:
            control = dict(control)
            key, kind = control.pop("id"), control.pop("type")
            fields = {swap(RENAME.get(kind, {})).get(k, k): v for k, v in control.items()}
            # Studio keeps a radius in native for every kind, a button too; the slider's is trackRadius
            own = ("trackColor", "trackWidth", "thumbColor", "thumbWidth", "thumbHeight", "thumbType") if kind == "slider" else ("radius",)
            names = swap(NATIVE.get(kind, {})) | {k: k for k in own}
            native = {names[k]: fields.pop(k) for k in list(fields) if k in names}
            layers.append({"key": key, "kind": kind, **ids[key], **fields, **({"native": native} if native else {})})
        page = {k: v for k, v in item.items() if k not in ("id", "role", "controls", "enabled")}
        extra = {"enabled": item["enabled"]} if item["role"] == "offline" else {}
        by_role[item["role"]].append({**extra, "page": {"key": item["id"], **page, **ids[item["id"]]}, "layers": layers})
    links = []
    for row in panel["interactions"]:
        for act in row["actions"]:
            if row["event"] not in KNOWN[0] or act["do"] not in KNOWN[1]:
                raise ValueError(f"Studio/2 cannot hold {row['event']} → {act['do']} yet")
            links.append({"key": act["id"], "source": row["control"], "event": row["event"], "action": act["do"], "target": act["screen"]})
    return {"schema": STUDIO, "document": {
        "profile": target["profile"], "name": panel["name"], "startPage": panel["start"], "offline": by_role["offline"][0],
        "pages": by_role["page"], "popups": by_role["popup"],
        "resources": [{"key": a["id"], "file": a["file"], "resourceName": a["name"]} for a in panel["assets"]], "links": links}}


def problems(panel):
    """The rules a JSON Schema cannot express: unique ids and references that lead somewhere."""
    found, roles, controls = [], {}, {}
    if panel.get("format") != FORMAT:
        return [f"format is {panel.get('format')}, not {FORMAT}"]
    for item in panel["screens"]:
        for key in [item["id"], *(c["id"] for c in item["controls"])]:
            if key in roles or key in controls:
                found.append(f"id {key} is used twice")
        roles[item["id"]] = item["role"]
        controls.update({c["id"]: c for c in item["controls"]})
    signals = {s["id"]: s for s in panel.get("signals", [])}
    assets = {a["id"] for a in panel.get("assets", [])}
    if roles.get(panel["start"]) != "page":
        found.append(f"start {panel['start']} is not a page")
    if list(roles.values()).count("offline") > 1:
        found.append("more than one offline screen")

    def signal(key, owner, way):
        if key not in signals:
            found.append(f"{owner}: no signal {key}")
        elif signals[key]["direction"] not in (way, "both"):
            found.append(f"{owner}: signal {key} does not go {way}")

    for key, control in controls.items():
        bind, states = control.get("bind", {}), control.get("states", {})
        if "value" in bind:
            signal(bind["value"], key, "fromRoom")
        for row in bind.get("states", []):
            signal(row["signal"], key, "fromRoom")
            if row["state"] not in states:
                found.append(f"{key}: no state {row['state']}")
        found += [f"{key}: no asset {s['image']}" for s in states.values() if "image" in s and s["image"] not in assets]
    for row in panel.get("interactions", []):
        if row["control"] not in controls:
            found.append(f"no control {row['control']}")
        for act in row["actions"]:
            if act["do"] == "send":
                signal(act["signal"], row["control"], "toRoom")
            elif act["do"] in KNOWN[1] and roles.get(act["screen"]) != ("page" if act["do"] == "navigate" else "popup"):
                found.append(f"{row['control']}: {act['do']} cannot lead to {act['screen']}")
    for key in panel.get("targets", {}).get(TARGET, {}).get("objects", {}):
        if key not in roles and key not in controls:
            found.append(f"{TARGET}: no object {key}")
    return found


def load(path):
    return json.loads(Path(path).read_text(encoding="utf-8"))


def text(value):
    raw = json.dumps(value, ensure_ascii=False, indent=2)
    return re.sub(r"\[\s+(-?[\d.]+),\s+(-?[\d.]+),\s+(-?[\d.]+),\s+(-?[\d.]+)\s+\]", r"[\1, \2, \3, \4]", raw) + "\n"


def main(args):
    if len(args) == 2 and args[0] == "check":
        found = problems(load(args[1]))
        print("\n".join(found) or "OK")
        return 1 if found else 0
    if len(args) != 3 or args[0] not in ("to", "from"):
        print(__doc__)
        return 2
    result = (to_open if args[0] == "to" else from_open)(load(args[1]))
    with open(args[2], "x", encoding="utf-8", newline="\n") as file:
        file.write(text(result))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
