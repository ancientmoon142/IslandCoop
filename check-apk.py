# SPDX-License-Identifier: GPL-3.0-only
"""Read only the compatibility metadata needed for v1.05ac. Never extract game content."""

import argparse
from pathlib import Path
import re
import struct
import zipfile

ROOT = Path(__file__).resolve().parent
TYPE_ROW = struct.Struct("<17i8HII")
METHOD_ROW = struct.Struct("<6i4H")
DATA = "assets/bin/Data/"

# Method arity alone would not catch a new order for the Boolean flags.
PARAMETERS = {
    ("GameManager", "PerformAction"): ("_Action", "_ReceivingCard", "_FastMode"),
    ("GameManager", "GiveCard"): ("_Data", "_Complete"),
    ("GameManager", "RemoveCard"): ("_Card", "_NoDelay", "_DoDrops", "_RemoveOption", "_DontSpillLiquid"),
    ("GameLoad", "AutoSaveGame"): ("_Checkpoint",),
    ("CardAction", "QuickRequirementsCheck"): ("_Card", "_CheckIfEffect"),
}

SPEC = {
    "GameManager": (
        "CurrentPlayerCharacter DaySettings DayTimePoints CurrentDay CurrentMiniTicks "
        "CurrentEnvironment CurrentTravelIndex PrevEnvironment CardsLoaded AllStats AllCards "
        "PerformingAction CurrentState CurrentGameState RootAction CurrentOutOfBaseAction "
        "CurrentActionCounter AnyActionBlockers CurrentWeatherCard TimeOptions CurrentEventCard "
        "DraggedCard IsInitializing EnvironmentTransition IsCatchingUp LeavingEnvironment "
        "PerformingObjectiveActions",
        "RemoveCard/5 GiveCard/2 PerformAction/3",
    ),
    "GameLoad": (
        "Instance Games CurrentGameDataIndex",
        "AutoSaveGame/1",
    ),
    "GameSaveFile": (
        "FileName SlotIndex MainData",
        "",
    ),
    "GameSaveData": (
        "CurrentDay CurrentDayTimePoints CurrentMiniTicks CurrentCharacter CurrentTravelIndex "
        "CurrentEnvironmentCard CurrentCardsData",
        "",
    ),
    "CardSaveData": (
        "CardID SlotInformation NotYetCreated",
        "",
    ),
    "GameStates": (
        "SELECT NIGHT PLAYINGCARD",
        "",
    ),
    "MBSingleton`1": (
        "Instance",
        "",
    ),
    "DayTimeSettings": (
        "DailyPoints MiniTicksPerTick UseMiniTicks PointToHours MiniTicksToHours",
        "",
    ),
    "InGameStat": (
        "StatModel CurrentBaseValue",
        "",
    ),
    "GameStat": (
        "BaseRatePerTick MinMaxValue",
        "",
    ),
    "InGameCardBase": (
        "CardModel CurrentSlotInfo CardCreationIndex Destroyed InBackground IsInventoryCard "
        "IsPinned IsBlueprintInstance BlueprintBuildPercentage MarkedAsBlueprintIngredient "
        "IsPerformingAction HasInventoryContent CurrentContainer ContainedLiquid CustomName",
        "",
    ),
    "CardData": (
        "CardType CardName UniqueOnBoard HasInventory IsEquipment CanContainLiquid IsTravelCard "
        "HasOnDestroyDrops SpoilageTime UsageDurability FuelCapacity Progress SpecialDurability1 "
        "SpecialDurability2 SpecialDurability3 SpecialDurability4",
        "",
    ),
    "OptionalValue": (
        "Active",
        "",
    ),
    "UniqueIDScriptable": (
        "UniqueID",
        "GetFromID/1",
    ),
    "CardAction": (
        "ActionName TotalDaytimeCost DaytimeCost UnmodifiedDaytimeCost MiniTicksCost "
        "IsTravellingAction DestroysReceivingCard",
        "EnoughDaylightPoints/0 QuickRequirementsCheck/2",
    ),
    "SpecialActionSet": (
        "Actions",
        "",
    ),
    "LocalizedString": (
        "LocalizationKey DefaultText LocalizedText",
        "",
    ),
    "PlayerCharacter": (
        "CharacterName",
        "",
    ),
    "RemoveOption": (
        "Standard",
        "",
    ),
    "SlotInfo": (
        "SlotType",
        "",
    ),
    "SlotsTypes": (
        "Item Base",
        "",
    ),
    "CardTypes": (
        "Base Item Blueprint Weather",
        "",
    ),
    "MonoBehaviour": (
        "",
        "StartCoroutine/1",
    ),
    "GUI": (
        "",
        "Button/2",
    ),
    "Rect": (
        "",
        ".ctor/4",
    ),
    "Screen": (
        "width height",
        "",
    ),
}


# Stripping can leave the menu prefabs intact while removing a required setter.
# Qualify types so another Object, Button or Image cannot satisfy a check.
UI_SPEC = {
    "UnityEngine.Object": "op_Implicit/1 Destroy/1 get_name/0",
    "UnityEngine.GameObject": ".ctor/2 transform activeInHierarchy SetActive/1 AddComponent/1 GetComponent/1",
    "UnityEngine.Component": "transform gameObject",
    "UnityEngine.Transform": "SetParent/2 root childCount GetChild/1",
    "UnityEngine.RectTransform": "set_anchorMin/1 set_anchorMax/1 set_pivot/1 set_anchoredPosition/1 set_sizeDelta/1",
    "UnityEngine.Vector2": ".ctor/2",
    "UnityEngine.Resources": "FindObjectsOfTypeAll/1",
    "UnityEngine.Events.UnityEvent": "AddListener/1",
    "UnityEngine.Canvas": "renderMode set_sortingOrder/1",
    "UnityEngine.EventSystems.EventSystem": "current",
    "UnityEngine.UI.GraphicRaycaster": "Raycast/2",
    "UnityEngine.UI.Image": "sprite set_sprite/1 type set_type/1 pixelsPerUnitMultiplier set_pixelsPerUnitMultiplier/1",
    "UnityEngine.UI.Graphic": "color set_color/1 material set_material/1 set_raycastTarget/1",
    "UnityEngine.UI.Button": "onClick",
    "UnityEngine.UI.Selectable": "colors set_colors/1 spriteState set_spriteState/1 transition set_transition/1 "
                                 "navigation set_navigation/1 set_targetGraphic/1",
    "UnityEngine.UI.Navigation": "set_mode/1",
    "TMPro.TMP_Text": "font set_font/1 fontSharedMaterial set_fontSharedMaterial/1 color set_color/1 fontStyle "
                       "set_fontStyle/1 set_fontSize/1 set_fontSizeMin/1 set_fontSizeMax/1 set_alignment/1 set_text/1 "
                       "set_overflowMode/1 set_enableAutoSizing/1 set_enableWordWrapping/1 set_richText/1",
    "TMPro.TextAlignmentOptions": "Center",
    "TMPro.TextOverflowModes": "Truncate",
    "TMPro.TextMeshProUGUI": ".ctor/0",
    "OptionsMenu": "FontSetText",
    "DynamicFontText": "FontID",
    "FontSettings": "FontObject FontMat",
    "FontsManager": "GetSettingsForID/1",
}
SPEC.update({name: ("", calls) for name, calls in UI_SPEC.items()})


# Extra fields used for native character, book and extended stock support.
CONTENT = {
    "GameManager": "CurrentGamemode IsSafeMode CharacterDifficultyScore LocationCards EncounteredEvents UnlockedImprovements BlueprintModelCards AllPerks AllObjectives HiddenObjectives CurrentExplorableCard",
    "Gamemode": "PlayableCharacters PremadeCustomCharacters ModeName",
    "PlayerCharacter": "CustomCharacter PortraitID CharacterScore Environment Weather Locations StartingClothes BaseAndItemCards CharacterPerks",
    "CharacterPerk": "PerkName DifficultyRating OverrideWeather OverrideEnvironment AddedCards EquippedCards",
    "GameSaveData": "CharacterData",
    "PlayerCharacterSaveData": "CharacterName PortraitID CharacterPerks IsValid",
    "UniqueIDScriptable": "AllUniqueObjects",
    "CardTypes": "Location Event Environment Weather Hand Explorable Liquid EnvImprovement EnvDamage",
    "CardData": "CanPile CannotBeTrashed IsTravellingCard IsWeapon IsArmor IsAmmo IsCover HasPassiveEffects HasRemoteEffects CanCook CardTags EquipmentTags CardInteractions DismantleActions BlueprintStages BlueprintResult",
    "CardTag": "InGameName",
    "EquipmentTag": "InGameName",
    "BlueprintStage": "RequiredElements",
    "BlueprintElement": "RequiredCard RequiredTabGroup DontSpend RequiredQuantity",
    "CardDrop": "DroppedCard",
    "CardTabGroup": "TabName",
    "GameStat": "GameName VisibleInDetailedList",
    "StatStatus": "GameName",
    "InGameStat": "NormalizedVisibleValue CurrentStatuses",
    "InGameCardBase": "HasExternalPassiveEffects CurrentLiquidQuantity CurrentSpoilagePercent CurrentUsagePercent CurrentFuelPercent",
    "CompletableObject": "Complete CompletionPercent",
    "Objective": "JournalObjective ObjectiveDescription",
    "EncounterPopup": "OngoingEncounter CurrentEncounter",
    "InGameEncounter": "EncounterModel",
    "Encounter": "EncounterTitle EnemyName PlayerActions",
    "GenericEncounterPlayerAction": "ActionName",
    "PerkGroup": "GroupName",
    "PerkTabGroup": "TabName",
    "BookmarkGroup": "GroupName",
    "GameModifierPackage": "PackageName",
}
BOOK_LINKS = {
    "GuideManager": "AllEntries GuidePages",
    "GuideEntry": "GetLocalizedTitle GetLocalizedDescription OverrideTitle AssociatedCards AssociatedStats RelatedEntries ExplicitPage",
    "GameManager": "Journal Guide DefaultGuide DefaultJournal CurrentModifierPackages AllSelfActions AllBlueprintModels PurchasableBlueprintCards",
    "PlayerCharacter": "Journal Guide InitialStatModifiers",
    "CharacterPerk": "PerkDescription PerkUnlockConditions StartingStatModifiers PassiveStatModifiers",
    "CompletableObject": "StartUnlocked CardsOnBoardObjectives NestedObjectives",
    "CardOnBoardSubObjective": "Quantity Card",
    "ObjectiveSubObjective": "ObjectiveCondition",
    "Objective": "RelatedPages OnCompleteActions",
    "ContentDisplayer": "AllPages",
    "ContentPage": "PageTitle Sections",
    "ContentSection": "Entries",
    "PieceOfInfo": "Title Content CanShow RelatedObjective",
    "SelfTriggeredAction": "Actions",
    "CardData": "CardDescription UnlockConditionsDesc BPRandomSingleDrop ExplicitBlueprintNeeded DefaultEnvCards BlueprintStatModifications PassiveStatEffects BuildingCardConditions BlueprintCardConditions BuildingTagConditions BlueprintTagConditions OnStatsChangeActions",
    "BlueprintElement": "RequiredLiquidContent",
    "LiquidContentCondition": "RequiredLiquid RequiredGroup IsActive IsEmpty RequiredQuantity",
    "CardAction": "ActionDescription StatModifications ProducedCards BlueprintsFullUnlock RequiredCardsOnBoard RequiredTagsOnBoard RequiredStatValues",
    "CardOnCardAction": "CompatibleCards",
    "CardInteractionTrigger": "TriggerCards TriggerTags",
    "CardOnBoardCondition": "TriggerCard Inverted",
    "TagOnBoardCondition": "TriggerTag Inverted",
    "CardsDropCollection": "DroppedCards CreatedLiquid DroppedEncounter",
    "LiquidDrop": "LiquidCard",
    "CardDrop": "Quantity",
    "CardTabGroup": "IncludedCards",
    "BookmarkGroup": "IncludedCards",
    "ExclusiveCardOnBoardGroup": "ExclusiveCards",
    "Gamemode": "ModeDescription InitialStatModifiers BaseAndItemCards Locations Environment Weather",
    "GameModifierPackage": "PackageDescription StartingStatModifiers AddedCards",
    "PerkGroup": "PerksList",
    "PerkTabGroup": "ContainedPerks",
    "GameStat": "Description RequiredPerks Statuses",
    "StatStatus": "Description EffectsOnStats",
    "StatModifier": "Stat",
    "StatValueTrigger": "Stat"
}
for owner, members in [*CONTENT.items(), *BOOK_LINKS.items()]:
    previous, calls = SPEC.get(owner, ("", ""))
    SPEC[owner] = ((previous + " " + members).strip(), calls)


def require(ok, message):
    if not ok:
        raise ValueError(message)


def read_entry(archive, relative):
    item = archive.getinfo(DATA + relative)
    require(item.file_size <= 64 * 1024 * 1024, "Unexpected metadata size")
    return archive.read(item)


def check_bindings(raw):
    header = struct.unpack_from("<66I", raw)
    require(header[:2] == (0xFAB11BAF, 24), "Incompatible IL2CPP metadata version")
    for index, size in ((6, 1), (12, METHOD_ROW.size), (22, 12), (24, 12), (40, TYPE_ROW.size)):
        start, length = header[index:index + 2]
        require(length % size == 0 and start + length <= len(raw), "Unexpected table boundary")

    def read_string(offset):
        require(0 <= offset < header[7], "Invalid string reference")
        start = header[6] + offset
        end = raw.index(b"\0", start, header[6] + header[7])
        return raw[start:end].decode("utf-8")

    def name_at(table, entry):
        require(0 <= entry < header[table + 1] // 12, "Invalid name reference")
        return read_string(struct.unpack_from("<i", raw, header[table] + 12 * entry)[0])

    types, signatures = set(), set()
    for owner in range(header[41] // TYPE_ROW.size):
        row = TYPE_ROW.unpack_from(raw, header[40] + owner * TYPE_ROW.size)
        name = read_string(row[0])
        full_name = read_string(row[1]) + "." + name
        if full_name in UI_SPEC:
            name = full_name
        if name not in SPEC:
            continue
        keys = {name_at(24, j) for j in range(row[9], row[9] + row[19])}
        for j in range(row[10], row[10] + row[17]):
            require(0 <= j < header[13] // METHOD_ROW.size, "Invalid method reference")
            method = METHOD_ROW.unpack_from(raw, header[12] + j * METHOD_ROW.size)
            require(method[1] == owner, "Method owner mismatch")
            label = read_string(method[0])
            arity = method[-1]
            keys.add(f"{label}/{arity}")
            if label.startswith("get_"):
                keys.add(label[4:])
            key = (name, label)
            if key in PARAMETERS:
                actual = tuple(name_at(22, method[3] + i) for i in range(arity))
                if actual == PARAMETERS[key]:
                    signatures.add(key)
        missing = set(" ".join(SPEC[name]).split()) - keys
        if not missing:
            print("APK_OK", name, len(keys.intersection(" ".join(SPEC[name]).split())), "required names or arities")
            types.add(name)
    require(types == SPEC.keys(), f"Unsupported types or members: {sorted(SPEC.keys() - types)}")
    require(signatures == PARAMETERS.keys(), f"Unexpected parameter order: {sorted(PARAMETERS.keys() - signatures)}")
    print(f"APK_OK {len(signatures)} ordered game method signatures")


def check_identifiers(archive):
    source = (ROOT / "Mod/Materials.cs").read_text()
    ids = re.findall(r'\("([a-zA-Z0-9]+)",\s*"([a-f0-9]{32})"\)', source)
    pending = dict(ids)
    require(len(pending) == len({item[1] for item in ids}) == len(ids) == 31,
            "Review the supported material list")
    for suffix in (106, 107, 108, 116, 117, 118, 122, 124):
        raw = read_entry(archive, f"sharedassets0.assets.split{suffix}")
        for label, uid in list(pending.items()):
            entry = label.encode() + b"\0" * (-len(label) % 4) + struct.pack("<I", 32) + uid.encode()
            if entry in raw:
                del pending[label]
    require(not pending, f"Missing identifiers for: {sorted(pending)}")
    print("APK_OK 31 unique candidate material and facility IDs")
    raw = read_entry(archive, "sharedassets0.assets.split129")
    roles = (ROOT / "Mod/Survivors.cs").read_text()
    pairs = re.findall(r'\(Survivor\.(\w+), "([a-f0-9]{32})"\)', roles)
    require({name for name, _ in pairs} == {"Hunter", "Farmer", "Tourist", "Mermaid"}
            and len({uid for _, uid in pairs}) == len(pairs) == 4, "Unexpected preset definitions")
    for label, uid in pairs:
        entry = struct.pack("<I", len(label)) + label.encode() + b"\0" * (-len(label) % 4)
        require(entry + struct.pack("<I", 32) + uid.encode() in raw, "Unknown preset " + label)
    print("APK_OK four preset identifiers and custom character save bindings")
    raw = read_entry(archive, "sharedassets0.assets.split130")
    game = (ROOT / "Mod/Game.cs").read_text()
    uid = re.search(r'Loneliness\s*=\s*"([a-f0-9]{32})"', game)[1]
    start = raw.index(b"Loneliness\0\0 \0\0\0" + uid.encode())
    require(struct.unpack_from("<fff", raw, start + 252) == (0, 4880, 1), "Loneliness settings changed")
    print("APK_OK Loneliness ID, range, base rate")
    raw = read_entry(archive, "sharedassets0.assets.split91")
    require(b"TimeSkipOptions_Actions[0].ActionName,Rest," in raw, "Rest localization key changed")
    print("APK_OK Rest localization key")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("apk", nargs="?", type=Path, default=Path.home() / "csti.apk")
    with zipfile.ZipFile(parser.parse_args().apk) as apk:
        require("lib/arm64-v8a/libil2cpp.so" in apk.namelist(), "Expected ARM64 IL2CPP")
        require(len(set(apk.namelist())) == len(apk.namelist()), "Duplicate archive entry")
        game = read_entry(apk, "globalgamemanagers")
        require(b"v1.05ac" in game and b"2019.4.38f1" in game, "Unsupported game or engine version")
        print("APK_OK arm64-v8a IL2CPP v1.05ac Unity 2019.4.38f1")
        check_bindings(read_entry(apk, "Managed/Metadata/global-metadata.dat"))
        check_identifiers(apk)
    print("STATIC_COMPAT_PASS")


if __name__ == "__main__":
    main()
