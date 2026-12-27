"""Local EXUI/5 bridge based on GUI-Studio crates/extron/src/converter.rs."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
from tempfile import TemporaryDirectory
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[3] / "figma-extron-exporter"
KIT = ROOT / "output/releases/0.8.8/smoke-kit"


def exporter(profile):
    cli = Path(os.getenv("EXTRON_STUDIO_CLI", KIT / "cli/Extron.Cli.dll"))
    if not cli.is_file():
        raise FileNotFoundError(cli)
    override = os.getenv("EXTRON_STUDIO_DONORS")
    registries = [Path(override)] if override is not None else [
        KIT / "samples/donors.json", ROOT / "samples/donors.json"]
    for registry in registries:
        if not registry.is_file():
            continue
        for donor in json.loads(registry.read_text(encoding="utf-8-sig"))["donors"]:
            if donor["id"] == profile and (registry.parent / donor["file"]).is_file():
                return cli, registry
    raise FileNotFoundError(f"No prepared donor for {profile} in {registries}")


def verify(report, profile, gdl):
    checks = re.fullmatch(r"([1-9][0-9]*)/\1 passed", report.get("checks", ""))
    if not checks or report.get("Contract") != "exui/5" or report.get("Profile") != profile:
        raise ValueError(f"Unconfirmed conversion: {report}")
    digest = hashlib.sha256(gdl.read_bytes()).hexdigest().upper()
    if not gdl.stat().st_size or digest != report.get("OutputSha256"):
        raise ValueError("GDL does not match conversion report")


def convert(package, output):
    if output.suffix.lower() != ".gdl":
        raise ValueError("Expected .gdl destination")
    if output.exists():
        raise FileExistsError(output)
    profile = package["manifest"]["profile"]
    cli, registry = exporter(profile)
    with TemporaryDirectory(dir=output.parent) as tmp:
        source, gdl = Path(tmp) / "screen.exui", Path(tmp) / "screen.gdl"
        with ZipFile(source, "x") as archive:
            for part in ("manifest", "screen"):
                archive.writestr(part + ".json", json.dumps(package[part], ensure_ascii=False))
        result = subprocess.run(
            ["dotnet", cli, "convert-package", source, gdl, "--registry", registry],
            capture_output=True, encoding="utf-8", timeout=120)
        if result.returncode:
            raise RuntimeError(result.stderr or result.stdout)
        report = json.loads(result.stdout)
        verify(report, profile, gdl)
        # Atomic publication without replacing a file created during conversion.
        os.link(gdl, output)
        return {key: report[key] for key in ("Profile", "checks", "OutputSha256")}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("document", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    prepared = subprocess.check_output(["node", Path(__file__).with_name("prepare.mjs"), args.document])
    print(json.dumps(convert(json.loads(prepared), args.output)))
