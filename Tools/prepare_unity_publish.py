#!/usr/bin/env python3
"""Copy the Unity project and its serialized asset dependencies to a new folder.

Run from any directory: python3 Tools/prepare_unity_publish.py /tmp/jet-fighter-publish
The destination must not exist. Review the result and third party licenses before publishing.
"""

import argparse
from collections import deque
from pathlib import Path
import re
import shutil

ROOT = Path(__file__).resolve().parents[1]
GUID = re.compile(rb"\bguid:\s*([0-9a-fA-F]{32})")
TEXT_EXTENSIONS = {
    ".meta", ".unity", ".prefab", ".asset", ".mat", ".controller",
    ".overridecontroller", ".anim", ".asmdef", ".asmref", ".inputactions",
    ".shadergraph", ".shadersubgraph", ".preset",
}
SOURCE_ROOTS = (
    "Assets/FlightPrototype",
    "Assets/Manhattan/Editor",
    "Assets/Manhattan/Runtime",
    "Assets/Manhattan/Source",
    "Assets/Resources",
)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    args = parser.parse_args()
    destination = args.destination.resolve()
    if destination.exists() or destination == ROOT or ROOT in destination.parents:
        parser.error("destination must be a new folder outside the project")

    assets = ROOT / "Assets"
    by_guid = {}
    for meta in assets.rglob("*.meta"):
        match = GUID.search(meta.read_bytes())
        if match:
            by_guid[match.group(1).lower()] = Path(str(meta)[:-5])

    pending = deque()
    selected = set()

    def add(path):
        if path.is_file() and path not in selected:
            selected.add(path)
            pending.append(path)

    def add_asset(path):
        add(path)
        add(Path(str(path) + ".meta"))
        for parent in path.parents:
            if parent == assets or assets not in parent.parents:
                break
            add(Path(str(parent) + ".meta"))

    for name in SOURCE_ROOTS:
        folder = ROOT / name
        for path in folder.rglob("*"):
            if path.is_file() and path.suffix != ".meta":
                add_asset(path)
    for path in assets.iterdir():
        if path.is_file() and path.suffix != ".meta":
            if path.name in {"New Controls.cs", "New Controls.inputactions",
                             "InputSystem.inputsettings.asset",
                             "UniversalRenderPipelineGlobalSettings.asset"}:
                add_asset(path)

    for folder in ("ProjectSettings", "Packages"):
        for path in (ROOT / folder).rglob("*"):
            add(path)
    for path in (ROOT / "ProjectSettings").rglob("*.asset"):
        for guid in GUID.findall(path.read_bytes()):
            target = by_guid.get(guid.lower())
            if target and target.is_file():
                add_asset(target)

    # Follow serialized references, including importer material remaps.
    while pending:
        path = pending.popleft()
        if path.suffix.lower() not in TEXT_EXTENSIONS:
            continue
        data = path.read_bytes()
        if b"\0" in data[:1024]:
            continue
        for guid in GUID.findall(data):
            target = by_guid.get(guid.lower())
            if target and target.is_file():
                add_asset(target)

    for name in (".gitignore", ".gitattributes"):
        add(ROOT / name)
    add(Path(__file__).resolve())

    destination.mkdir(parents=True)
    for path in sorted(selected):
        out = destination / path.relative_to(ROOT)
        out.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, out)

    manifest = destination / "PUBLISH_FILES.txt"
    manifest.write_text("".join(str(p.relative_to(ROOT)) + "\n" for p in sorted(selected)),
                        encoding="utf-8")
    size = sum(p.stat().st_size for p in selected)
    print(f"Prepared {len(selected)} files ({size / 1024**2:.1f} MiB) in {destination}")
    print(f"Review {manifest} and third party asset licenses before publishing.")


if __name__ == "__main__":
    main()
