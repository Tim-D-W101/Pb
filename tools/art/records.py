"""Writes a provenance record into game/data/assets.jsonc for art this repository's own scripts make (tools/art/players.py,
tools/art/voice-shift.py, tools/anim/build_clips.py's by hand): the record of the same id and kind is replaced where it
stands, so nothing else in the file moves, or added at the end."""
import datetime
import json
import pathlib

RECORDS = pathlib.Path(__file__).resolve().parents[2] / "game" / "data" / "assets.jsonc"


def put(kind, asset_id, script, prompt, files, notes, generator="made for this game"):
    text = RECORDS.read_text(encoding="utf-8")
    start = text.index("\n{") + 1
    data = json.loads(text[start:])
    record = {
        "id": asset_id, "kind": kind, "job": script, "generator": generator, "prompt": prompt, "source": script,
        "imported": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%d"), "files": files, "notes": notes,
    }
    at = next((i for i, a in enumerate(data["assets"]) if a["id"] == asset_id and a["kind"] == kind), None)
    if at is None:
        data["assets"].append(record)
    else:
        data["assets"][at] = record
    RECORDS.write_text(text[:start] + json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def drop(kind, asset_id):
    text = RECORDS.read_text(encoding="utf-8")
    start = text.index("\n{") + 1
    data = json.loads(text[start:])
    data["assets"] = [a for a in data["assets"] if not (a["id"] == asset_id and a["kind"] == kind)]
    RECORDS.write_text(text[:start] + json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
