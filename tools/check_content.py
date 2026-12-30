# SPDX-License-Identifier: GPL-3.0-only
"""Compare the handbook in both builds with a local v1.05ac Android catalogue.

The APK is never installed or executed. The schema is read using Mono.Cecil.
The fixture is passed over stdin and never placed in a build or a report.
"""

import argparse
from collections import Counter
import csv
import io
import json
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
import zipfile

from audit import ROOT, require
from game_catalogue import Assets, Layout, string
from scene_ui import verify_menus

sys.path.insert(0, str(ROOT / "Desktop"))
from team import PHONE, desktop_command  # noqa: E402

NAMES = {
    "CardData": "CardName", "CharacterPerk": "PerkName", "GameStat": "GameName",
    "Objective": "ObjectiveDescription", "Encounter": "EncounterTitle",
    "PlayerCharacter": "CharacterName", "Gamemode": "ModeName", "PerkTabGroup": "TabName",
    "BookmarkGroup": "GroupName", "PerkGroup": "GroupName", "GameModifierPackage": "PackageName",
    "SelfTriggeredAction": None, "LocalTickCounter": None, "EndgameLogCategory": None,
    "GuideEntry": "OverrideTitle", "ContentPage": "PageTitle", "CardTabGroup": "TabName",
    "CardTag": "InGameName", "EquipmentTag": "InGameName",
}
DESCRIPTIONS = {"CardData": "CardDescription", "CharacterPerk": "PerkDescription",
                "GameStat": "Description", "GuideEntry": "OverrideDescription"}
TYPES = "Item Base Location Event Environment Weather Hand Blueprint Explorable Liquid EnvImprovement EnvDamage".split()
ACTIONS = "CardInteractions DismantleActions OnStatsChangeActions PlayerActions OnCompleteActions Actions".split()
LINKS = "CharacterPerks AssociatedCards AssociatedStats RelatedEntries PlayableCharacters IncludedCards CardTags EquipmentTags".split()
START = "StartingClothes BaseAndItemCards Locations AddedCards EquippedCards".split()


def labels(apk):
    key = "assets/Localization/SimpCn.csv"
    require(apk.getinfo(key).file_size < 5 * 1024 * 1024, "Unexpected localisation table")
    source = apk.read(key).decode("utf-8").lstrip("\ufeff")
    return {r[0]: r[-1] for r in csv.reader(io.StringIO(source)) if len(r) >= 3}


def catalogue(apk, layout):
    language = labels(apk)
    index = {}
    database = []
    records = []
    names = Counter()
    categories = Counter()
    ids = set()

    def label(data):
        if not data:
            return None
        base = data["DefaultText"]
        translated = language.get(data["LocalizationKey"], "")
        if not (base or translated):
            return None
        return {"DefaultText": base, "LocalizedText": translated}

    assets = Assets(apk)
    for file, path, kind, raw in assets.definitions(set(NAMES) | {"GameDataBase"}):
        local_name, start = string(raw, 28)
        value, end = layout.record(raw, start, kind)
        require(end == len(raw), "Object layout mismatch for " + kind)

        def link(ref):
            if not ref or not ref[1]:
                return None
            require(0 <= ref[0] < len(assets.external[file]), "Invalid file reference in " + kind)
            return assets.external[file][ref[0]] + "-" + str(ref[1])

        if kind == "GameDataBase":
            database.extend(link(r) for r in value["AllData"])
            continue
        key = link((0, path))
        require(key not in index, "Duplicate object")
        index[key] = kind
        names[kind] += 1
        uid = value.get("UniqueID")
        if uid is not None:
            require(uid not in ids and re.fullmatch("[a-f0-9]{32}", uid), "Invalid or repeated catalogue ID")
            ids.add(uid)
        entry = dict(Key=key, Kind=kind, Name=local_name, Id=uid, Title=label(value.get(NAMES[kind])),
                     Description=label(value.get(DESCRIPTIONS.get(kind))))
        if kind == "CardData":
            card_type = value["CardType"]
            require(0 <= card_type < len(TYPES), "Unknown card type")
            entry["Category"] = TYPES[card_type]
            entry["UniqueOnBoard"] = bool(value["UniqueOnBoard"])
            entry["Stateful"] = any(value[k]["Active"] for k in (
                "SpoilageTime", "UsageDurability", "FuelCapacity", "Progress", "SpecialDurability1",
                "SpecialDurability2", "SpecialDurability3", "SpecialDurability4"))
            categories[TYPES[card_type]] += 1
            stages = []
            for stage in value["BlueprintStages"]:
                requirements = []
                for item in stage["RequiredElements"]:
                    fluid = item["RequiredLiquidContent"]
                    requirements.append(dict(Card=link(item["RequiredCard"]), Group=link(item["RequiredTabGroup"]),
                                             Quantity=item["RequiredQuantity"], Keep=bool(item["DontSpend"]),
                                             Active=bool(fluid["IsActive"]), Liquid=link(fluid["RequiredLiquid"]),
                                             LiquidGroup=link(fluid["RequiredGroup"]), Range=fluid["RequiredQuantity"]))
                stages.append(requirements)
            entry["Stages"] = stages
            entry["Results"] = [dict(Card=link(drop["DroppedCard"]), Quantity=drop["Quantity"])
                                for drop in value["BlueprintResult"]]
        if kind == "CharacterPerk":
            entry["Rating"] = value["DifficultyRating"]
            entry["Unlocked"] = bool(value["StartUnlocked"])
        if kind == "ContentPage":
            entry["Sections"] = [[dict(Title=label(note["Title"]), Content=label(note["Content"]),
                                       Goal=link(note["RelatedObjective"])) for note in section["Entries"]]
                                 for section in value["Sections"]]
        entry["Actions"] = []
        for group in ACTIONS:
            for action in value.get(group, []):
                trigger = action.get("CompatibleCards", {})
                drops = [dict(Encounter=link(batch["DroppedEncounter"]),
                              Liquid=link(batch["CreatedLiquid"]["LiquidCard"]),
                              Items=[dict(Card=link(drop["DroppedCard"]), Quantity=drop["Quantity"])
                                     for drop in batch["DroppedCards"] if drop["DroppedCard"][1]])
                         for batch in action.get("ProducedCards", [])]
                entry["Actions"].append(dict(
                    Group=group, ActionName=label(action.get("ActionName")),
                    ActionDescription=label(action.get("ActionDescription")),
                    DaytimeCost=action.get("DaytimeCost", 0), Drops=drops,
                    Cards=list(filter(None, map(link, trigger.get("TriggerCards", [])))),
                    Tags=list(filter(None, map(link, trigger.get("TriggerTags", [])))),
                ))
        for group in LINKS + START:
            if group in value:
                entry[group] = list(filter(None, (link(obj) for obj in value[group])))
        for group in ("Environment", "Weather", "ExplicitPage"):
            if group in value:
                entry[group] = link(value[group])
        records.append(entry)

    registered = {item["Key"] for item in records if item["Id"] is not None}
    require(registered == set(database) and len(database) == len(registered), "Game database coverage mismatch")
    require(all(names[k] > 0 for k in NAMES) and len(ids) == len(database), "Missing definitions")
    print("DATABASE_PASS", len(ids), "registered", " ".join(k + "=" + str(names[k]) for k in sorted(names)), flush=True)
    print("CATEGORIES", " ".join(k + "=" + str(categories[k]) for k in TYPES), flush=True)
    return records


def cross_play(payload, source, target, count):
    """Route the actual request and response frames in memory, never to logs."""
    fixture = struct.pack("<I", len(payload)) + payload

    def worker(command, operation, frames=b""):
        result = subprocess.run(command + ["catalogue", operation], input=fixture + frames,
                                cwd=ROOT, stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=180)
        require(result.returncode == 0, "Catalogue transfer worker failed at " + operation)
        return result.stdout

    requests = worker(source, "send")
    replies = worker(target, "host", requests)
    summary = worker(source, "receive", replies).decode("ascii").strip()
    require(summary == f"CROSS_PASS goals={count} rounds={(count + 3) // 4}", "Incomplete team transfer")
    return summary


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("apk", type=Path)
    parser.add_argument("managed", type=Path)
    args = parser.parse_args()
    desktop = desktop_command()
    android = [os.environ.get("COOP_DOTNET", "dotnet"), PHONE / "IslandCoop.Tests.dll"]
    schema = subprocess.check_output(desktop + ["schema", args.managed.resolve(strict=True)], text=True, cwd=ROOT)
    with zipfile.ZipFile(args.apk) as apk:
        verify_menus(apk)
        records = catalogue(apk, Layout(schema))
    # Escape all Unicode so the transport is independent of the terminal codepage.
    payload = (json.dumps(records, separators=(",", ":"), allow_nan=False) + "\n").encode("ascii")
    require(len(payload) < 32 * 1024 * 1024, "Fixture exceeds test budget")
    del records
    counts = []
    for platform, cmd in (("desktop", desktop), ("android", android)):
        result = subprocess.run(cmd + ["catalogue"], input=payload, cwd=ROOT, stdout=subprocess.PIPE, check=True)
        output = result.stdout.decode("ascii").splitlines()
        require(len(output) == 1 and re.fullmatch(r"CATALOGUE_PASS [a-zA-Z0-9= ]+", output[0]),
                "Unexpected catalogue result")
        print(platform, output[0], flush=True)
        report = {key: int(value) for key, value in re.findall(r"([a-zA-Z]+)=([0-9]+)", output[0])}
        require(report["notebook"] == report["descriptions"] == report["goalRoundTrips"] and
                report["notePages"] >= report["notebook"] and report["chapters"] == 26, "Incomplete UI coverage")
        counts.append(report["goalRoundTrips"])
    require(counts[0] == counts[1] and counts[0] > 0, "Inconsistent goal totals")
    for label, source, target in (("desktop", desktop, android), ("android", android, desktop)):
        print(label, cross_play(payload, source, target, counts[0]), flush=True)
    print("BOTH_CATALOGUES_PASS")


if __name__ == "__main__":
    main()
