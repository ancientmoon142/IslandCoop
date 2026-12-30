// SPDX-License-Identifier: GPL-3.0-only
using Mono.Cecil;
using Island;

// Optional offline check. Read type metadata only. Never load or execute
// the game assembly, and do not put it in the build or test output.
internal static class Contracts
{
    public static void Check(string folder)
    {
        int checkedMembers = 0;
        var missing = new List<string>();
        void Expect(bool match, string api)
        {
            if (match)
                checkedMembers++;
            else
                missing.Add(api);
        }
        string FileOf(string assembly) => Path.Combine(folder, assembly + ".dll");
        using var game = ModuleDefinition.ReadModule(FileOf("Assembly-CSharp"));
        void Fields(string name, string type, string members)
        {
            var t = game.GetType(name);
            foreach (string member in members.Split(' '))
            {
                var actual = t?.Fields.FirstOrDefault(x => x.Name == member)?.FieldType ??
                    t?.Properties.FirstOrDefault(x => x.GetMethod != null && x.Name == member)?.PropertyType;
                Expect(actual != null && (type == "*" || actual.FullName == type), name + "." + member);
            }
        }
        void Method(string name, string result, string method, bool isStatic, params string[] types)
        {
            Expect(game.GetType(name)?.Methods.Any(m => m.Name == method && m.IsStatic == isStatic &&
                m.ReturnType.FullName == result && m.Parameters.Select(x => x.ParameterType.FullName).SequenceEqual(types)) == true,
                name + "." + method);
        }

        const string Bool = "System.Boolean", Int = "System.Int32", Text = "System.String", Float = "System.Single";
        const string List = "System.Collections.Generic.List`1";
        Fields("MBSingleton`1", "*", "Instance");
        Fields("GameManager", "PlayerCharacter", "CurrentPlayerCharacter");
        Fields("GameManager", "CardData", "CurrentEnvironment PrevEnvironment");
        Fields("GameManager", "DayTimeSettings", "DaySettings");
        Fields("GameManager", Int, "CurrentDay DayTimePoints CurrentMiniTicks CurrentTravelIndex CurrentActionCounter");
        Fields("GameManager", Bool, "CardsLoaded IsInitializing IsCatchingUp EnvironmentTransition LeavingEnvironment PerformingAction PerformingObjectiveActions AnyActionBlockers");
        Fields("GameManager", "GameStates", "CurrentState");
        Fields("GameManager", "CardAction", "RootAction CurrentOutOfBaseAction");
        Fields("GameManager", "*", "DraggedCard CurrentEventCard CurrentWeatherCard TimeOptions");
        Fields("GameManager", List + "<InGameStat>", "AllStats");
        Fields("GameManager", List + "<InGameCardBase>", "AllCards");
        Fields("DayTimeSettings", Int, "DailyPoints MiniTicksPerTick");
        Fields("DayTimeSettings", Bool, "UseMiniTicks");
        Fields("DayTimeSettings", Float, "PointToHours MiniTicksToHours");
        Fields("GameStates", "GameStates", "SELECT NIGHT PLAYINGCARD");
        Fields("UniqueIDScriptable", Text, "UniqueID");
        Fields("PlayerCharacter", "LocalizedString", "CharacterName");
        Fields("LocalizedString", Text, "DefaultText LocalizedText LocalizationKey");
        Fields("InGameStat", "GameStat", "StatModel");
        Fields("InGameStat", Float, "CurrentBaseValue");
        Fields("GameStat", Float, "BaseRatePerTick");
        Fields("GameStat", "UnityEngine.Vector2", "MinMaxValue");
        Fields("GameLoad", "GameLoad", "Instance");
        Fields("GameLoad", Int, "CurrentGameDataIndex");
        Fields("GameLoad", List + "<GameSaveFile>", "Games");
        Fields("GameSaveFile", Int, "SlotIndex");
        Fields("GameSaveFile", Text, "FileName");
        Fields("GameSaveFile", "GameSaveData", "MainData");
        Fields("GameSaveData", Int, "CurrentDay CurrentDayTimePoints CurrentMiniTicks CurrentTravelIndex");
        Fields("GameSaveData", Text, "CurrentCharacter");
        Fields("GameSaveData", "CardSaveData", "CurrentEnvironmentCard");
        Fields("GameSaveData", List + "<CardSaveData>", "CurrentCardsData");
        Fields("CardSaveData", Text, "CardID");
        Fields("CardSaveData", Bool, "NotYetCreated");
        Fields("CardSaveData", "SlotInfo", "SlotInformation");
        Fields("SlotInfo", "SlotsTypes", "SlotType");
        Fields("SlotsTypes", "SlotsTypes", "Item Base");
        Fields("CardTypes", "CardTypes", "Item Base Blueprint");
        Fields("CardData", "LocalizedString", "CardName");
        Fields("CardData", "CardTypes", "CardType");
        Fields("CardData", Bool, "IsEquipment HasInventory UniqueOnBoard CanContainLiquid IsTravelCard HasOnDestroyDrops");
        Fields("CardData", "DurabilityStat", "SpoilageTime UsageDurability FuelCapacity Progress SpecialDurability1 SpecialDurability2 SpecialDurability3 SpecialDurability4");
        Fields("OptionalValue", Bool, "Active");
        Fields("InGameCardBase", "CardData", "CardModel");
        Fields("InGameCardBase", Bool, "Destroyed InBackground IsInventoryCard IsPinned MarkedAsBlueprintIngredient IsPerformingAction HasInventoryContent IsBlueprintInstance");
        Fields("InGameCardBase", "*", "CustomName BlueprintData ContainedLiquid CurrentContainer");
        Fields("InGameCardBase", Float, "BlueprintBuildPercentage");
        Fields("InGameCardBase", Int, "CardCreationIndex");
        Fields("InGameCardBase", "SlotInfo", "CurrentSlotInfo");
        Fields("GameManager/RemoveOption", "GameManager/RemoveOption", "Standard");
        Fields("SpecialActionSet", "*", "Actions");
        Fields("CardAction", Bool, "DestroysReceivingCard IsTravellingAction");
        Fields("CardAction", Int, "TotalDaytimeCost DaytimeCost UnmodifiedDaytimeCost MiniTicksCost");
        Fields("CardAction", "LocalizedString", "ActionName");
        // Character identity, native handbook and extra supply gates.
        Fields("GameManager", "Gamemode", "CurrentGamemode");
        Fields("GameManager", "System.Boolean", "IsSafeMode");
        Fields("GameManager", "System.Int32", "CharacterDifficultyScore");
        Fields("GameManager", "System.Collections.Generic.List`1<InGameCardBase>", "LocationCards");
        Fields("GameManager", "System.Collections.Generic.List`1<CardData>", "EncounteredEvents UnlockedImprovements BlueprintModelCards");
        Fields("GameManager", "System.Collections.Generic.List`1<CharacterPerk>", "AllPerks");
        Fields("GameManager", "System.Collections.Generic.List`1<Objective>", "AllObjectives HiddenObjectives");
        Fields("GameManager", "InGameCardBase", "CurrentExplorableCard");
        Fields("Gamemode", "PlayerCharacter[]", "PlayableCharacters PremadeCustomCharacters");
        Fields("Gamemode", "LocalizedString", "ModeName");
        Fields("PlayerCharacter", "System.Boolean", "CustomCharacter");
        Fields("PlayerCharacter", "System.String", "PortraitID");
        Fields("PlayerCharacter", "System.Int32", "CharacterScore");
        Fields("PlayerCharacter", "CardData", "Environment Weather");
        Fields("PlayerCharacter", "CardData[]", "Locations StartingClothes BaseAndItemCards");
        Fields("PlayerCharacter", "System.Collections.Generic.List`1<CharacterPerk>", "CharacterPerks");
        Fields("CharacterPerk", "LocalizedString", "PerkName");
        Fields("CharacterPerk", "System.Int32", "DifficultyRating");
        Fields("CharacterPerk", "CardData", "OverrideWeather OverrideEnvironment");
        Fields("CharacterPerk", "CardData[]", "AddedCards EquippedCards");
        Fields("GameSaveData", "PlayerCharacterSaveData", "CharacterData");
        Fields("PlayerCharacterSaveData", "System.String", "CharacterName PortraitID");
        Fields("PlayerCharacterSaveData", "System.Collections.Generic.List`1<System.String>", "CharacterPerks");
        Fields("PlayerCharacterSaveData", "System.Boolean", "IsValid");
        Fields("UniqueIDScriptable", "System.Collections.Generic.Dictionary`2<System.String,UniqueIDScriptable>", "AllUniqueObjects");
        Fields("CardTypes", "CardTypes", "Location Event Environment Weather Hand Explorable Liquid EnvImprovement EnvDamage");
        Fields("CardData", "System.Boolean", "CanPile CannotBeTrashed IsTravellingCard IsWeapon IsArmor IsAmmo IsCover HasPassiveEffects HasRemoteEffects CanCook");
        Fields("CardData", "CardTag[]", "CardTags");
        Fields("CardData", "EquipmentTag[]", "EquipmentTags");
        Fields("EquipmentTag", "LocalizedString", "InGameName");
        Fields("CardData", "CardOnCardAction[]", "CardInteractions");
        Fields("CardData", "System.Collections.Generic.List`1<DismantleCardAction>", "DismantleActions");
        Fields("CardData", "BlueprintStage[]", "BlueprintStages");
        Fields("CardData", "CardDrop[]", "BlueprintResult");
        Fields("CardTag", "LocalizedString", "InGameName");
        Fields("BlueprintStage", "BlueprintElement[]", "RequiredElements");
        Fields("BlueprintElement", "CardData", "RequiredCard");
        Fields("BlueprintElement", "CardTabGroup", "RequiredTabGroup");
        Fields("BlueprintElement", "System.Boolean", "DontSpend");
        Fields("BlueprintElement", "System.Int32", "RequiredQuantity");
        Fields("CardDrop", "CardData", "DroppedCard");
        Fields("CardTabGroup", "LocalizedString", "TabName");
        Fields("GameStat", "LocalizedString", "GameName");
        Fields("GameStat", "System.Boolean", "VisibleInDetailedList");
        Fields("StatStatus", "LocalizedString", "GameName");
        Fields("InGameStat", "System.Single", "NormalizedVisibleValue");
        Fields("InGameStat", "System.Collections.Generic.List`1<StatStatus>", "CurrentStatuses");
        Fields("InGameCardBase", "System.Boolean", "HasExternalPassiveEffects");
        Fields("InGameCardBase", "System.Single", "CurrentLiquidQuantity CurrentSpoilagePercent CurrentUsagePercent CurrentFuelPercent");
        Fields("CompletableObject", "System.Boolean", "Complete");
        Fields("CompletableObject", "System.Single", "CompletionPercent");
        Fields("Objective", "System.Boolean", "JournalObjective");
        Fields("Objective", "LocalizedString", "ObjectiveDescription");
        Fields("EncounterPopup", "System.Boolean", "OngoingEncounter");
        Fields("EncounterPopup", "InGameEncounter", "CurrentEncounter");
        Fields("InGameEncounter", "Encounter", "EncounterModel");
        Fields("Encounter", "LocalizedString", "EncounterTitle EnemyName");
        Fields("Encounter", "GenericEncounterPlayerAction[]", "PlayerActions");
        Fields("GenericEncounterPlayerAction", "LocalizedString", "ActionName");
        Fields("PerkGroup", "LocalizedString", "GroupName");
        Fields("PerkTabGroup", "LocalizedString", "TabName");
        Fields("BookmarkGroup", "LocalizedString", "GroupName");
        Fields("GameModifierPackage", "LocalizedString", "PackageName");
        // Locally displayed recipes, pages, action effects and requirements.
        Fields("GuideManager", List + "<GuideEntry>", "AllEntries");
        Fields("GuideManager", List + "<ContentPage>", "GuidePages");
        Fields("GuideEntry", List + "<GuideEntry>", "RelatedEntries");
        Fields("GuideEntry", List + "<CardData>", "AssociatedCards");
        Fields("GuideEntry", List + "<GameStat>", "AssociatedStats");
        Fields("GuideEntry", "ContentPage", "ExplicitPage");
        Fields("GuideEntry", "LocalizedString", "GetLocalizedTitle GetLocalizedDescription OverrideTitle");
        Fields("GameManager", "ContentDisplayer", "Journal Guide DefaultGuide DefaultJournal");
        Fields("GameManager", "System.Collections.Generic.List`1<GameModifierPackage>", "CurrentModifierPackages");
        Fields("GameManager", "System.Collections.Generic.List`1<SelfTriggeredAction>", "AllSelfActions");
        Fields("GameManager", "System.Collections.Generic.List`1<CardData>", "AllBlueprintModels PurchasableBlueprintCards");
        Fields("PlayerCharacter", "ContentDisplayer", "Journal Guide");
        Fields("PlayerCharacter", "StatModifier[]", "InitialStatModifiers");
        Fields("CharacterPerk", "LocalizedString", "PerkDescription PerkUnlockConditions");
        Fields("CharacterPerk", "StatModifier[]", "StartingStatModifiers PassiveStatModifiers");
        Fields("CompletableObject", "System.Boolean", "StartUnlocked");
        Fields("CompletableObject", "System.Collections.Generic.List`1<CardOnBoardSubObjective>", "CardsOnBoardObjectives");
        Fields("CompletableObject", "System.Collections.Generic.List`1<ObjectiveSubObjective>", "NestedObjectives");
        Fields("CardOnBoardSubObjective", "System.Int32", "Quantity");
        Fields("CardOnBoardSubObjective", "CardData", "Card");
        Fields("ObjectiveSubObjective", "Objective", "ObjectiveCondition");
        Fields("Objective", "System.Collections.Generic.List`1<ContentPage>", "RelatedPages");
        Fields("Objective", "System.Collections.Generic.List`1<CardAction>", "OnCompleteActions");
        Fields("ContentDisplayer", "System.Collections.Generic.List`1<ContentPage>", "AllPages");
        Fields("ContentPage", "LocalizedString", "PageTitle");
        Fields("ContentPage", "ContentSection[]", "Sections");
        Fields("ContentSection", "PieceOfInfo[]", "Entries");
        Fields("PieceOfInfo", "LocalizedString", "Title Content");
        Fields("PieceOfInfo", "System.Boolean", "CanShow");
        Fields("PieceOfInfo", "Objective", "RelatedObjective");
        Fields("SelfTriggeredAction", "FromStatChangeAction[]", "Actions");
        Fields("CardData", "LocalizedString", "CardDescription UnlockConditionsDesc");
        Fields("CardData", "System.Boolean", "BPRandomSingleDrop");
        Fields("CardData", "CardData", "ExplicitBlueprintNeeded");
        Fields("CardData", "CardData[]", "DefaultEnvCards");
        Fields("CardData", "StatModifier[]", "BlueprintStatModifications PassiveStatEffects");
        Fields("CardData", "CardOnBoardCondition[]", "BuildingCardConditions BlueprintCardConditions");
        Fields("CardData", "TagOnBoardCondition[]", "BuildingTagConditions BlueprintTagConditions");
        Fields("CardData", "FromStatChangeAction[]", "OnStatsChangeActions");
        Fields("BlueprintElement", "LiquidContentCondition", "RequiredLiquidContent");
        Fields("LiquidContentCondition", "CardData", "RequiredLiquid");
        Fields("LiquidContentCondition", "CardTabGroup", "RequiredGroup");
        Fields("LiquidContentCondition", "System.Boolean", "IsActive IsEmpty");
        Fields("LiquidContentCondition", "UnityEngine.Vector2", "RequiredQuantity");
        Fields("CardAction", "LocalizedString", "ActionDescription");
        Fields("CardAction", "StatModifier[]", "StatModifications");
        Fields("CardAction", "CardsDropCollection[]", "ProducedCards");
        Fields("CardAction", "CardData[]", "BlueprintsFullUnlock");
        Fields("CardAction", "CardOnBoardCondition[]", "RequiredCardsOnBoard");
        Fields("CardAction", "TagOnBoardCondition[]", "RequiredTagsOnBoard");
        Fields("CardAction", "StatValueTrigger[]", "RequiredStatValues");
        Fields("CardOnCardAction", "CardInteractionTrigger", "CompatibleCards");
        Fields("CardInteractionTrigger", "CardData[]", "TriggerCards");
        Fields("CardInteractionTrigger", "CardTag[]", "TriggerTags");
        Fields("CardOnBoardCondition", "CardData", "TriggerCard");
        Fields("CardOnBoardCondition", "System.Boolean", "Inverted");
        Fields("TagOnBoardCondition", "CardTag", "TriggerTag");
        Fields("TagOnBoardCondition", "System.Boolean", "Inverted");
        Fields("CardsDropCollection", "CardDrop[]", "DroppedCards");
        Fields("CardsDropCollection", "LiquidDrop", "CreatedLiquid");
        Fields("CardsDropCollection", "Encounter", "DroppedEncounter");
        Fields("LiquidDrop", "CardData", "LiquidCard");
        Fields("CardDrop", "UnityEngine.Vector2Int", "Quantity");
        Fields("CardTabGroup", "System.Collections.Generic.List`1<CardData>", "IncludedCards");
        Fields("BookmarkGroup", "System.Collections.Generic.List`1<CardData>", "IncludedCards");
        Fields("ExclusiveCardOnBoardGroup", "System.Collections.Generic.List`1<CardData>", "ExclusiveCards");
        Fields("Gamemode", "LocalizedString", "ModeDescription");
        Fields("Gamemode", "StatModifier[]", "InitialStatModifiers");
        Fields("Gamemode", "CardData[]", "BaseAndItemCards Locations");
        Fields("Gamemode", "CardData", "Environment Weather");
        Fields("GameModifierPackage", "LocalizedString", "PackageDescription");
        Fields("GameModifierPackage", "StatModifier[]", "StartingStatModifiers");
        Fields("GameModifierPackage", "CardData[]", "AddedCards");
        Fields("PerkGroup", "CharacterPerk[]", "PerksList");
        Fields("PerkTabGroup", "System.Collections.Generic.List`1<CharacterPerk>", "ContainedPerks");
        Fields("GameStat", "LocalizedString", "Description");
        Fields("GameStat", "CharacterPerk[]", "RequiredPerks");
        Fields("GameStat", "StatStatus[]", "Statuses");
        Fields("StatStatus", "LocalizedString", "Description");
        Fields("StatStatus", "StatModifier[]", "EffectsOnStats");
        Fields("StatModifier", "GameStat", "Stat");
        Fields("StatValueTrigger", "GameStat", "Stat");
        Method("UniqueIDScriptable", "UniqueIDScriptable", "GetFromID", true, Text);
        Method("GameManager", "System.Void", "GiveCard", true, "CardData", Bool);
        Method("GameManager", "System.Collections.IEnumerator", "RemoveCard", false, "InGameCardBase", Bool, Bool, "GameManager/RemoveOption", Bool);
        Method("GameManager", "UnityEngine.Coroutine", "PerformAction", true, "CardAction", "InGameCardBase", Bool);
        Method("CardAction", Bool, "QuickRequirementsCheck", false, "InGameCardBase", Bool);
        Method("CardAction", Bool, "EnoughDaylightPoints", false);
        Method("GameLoad", Bool, "AutoSaveGame", false, Bool);
        Console.WriteLine($"GAME_API matched={checkedMembers} missing={missing.Count}");

        using var plugin = ModuleDefinition.ReadModule(typeof(Session).Assembly.Location);
        var refs = plugin.GetMemberReferences().OfType<MethodReference>()
            .Where(x => x.DeclaringType.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal))
            .GroupBy(x => x.DeclaringType.Scope.Name);
        int before = checkedMembers;
        foreach (var group in refs)
        {
            using var module = ModuleDefinition.ReadModule(FileOf(group.Key));
            foreach (var reference in group)
            {
                var fn = reference.GetElementMethod();
                var type = module.GetType(fn.DeclaringType.GetElementType().FullName);
                Expect(type?.Methods.Any(m => m.IsPublic && m.Name == fn.Name && m.HasThis == fn.HasThis &&
                    m.GenericParameters.Count == fn.GenericParameters.Count &&
                    (m.ReturnType.FullName == fn.ReturnType.FullName || m.ReturnType.IsGenericParameter && fn.ReturnType.IsGenericParameter) &&
                    m.Parameters.Select(p => p.ParameterType.FullName).SequenceEqual(fn.Parameters.Select(p => p.ParameterType.FullName))) == true,
                    fn.FullName);
            }
        }
        using var core = ModuleDefinition.ReadModule(FileOf("UnityEngine.CoreModule"));
        Expect(core.GetType("UnityEngine.MonoBehaviour").Methods.Any(m => m.Name == "StartCoroutine" &&
            m.Parameters.Count == 1 && m.Parameters[0].ParameterType.FullName == "System.Collections.IEnumerator"), "StartCoroutine");
        using var ui = ModuleDefinition.ReadModule(FileOf("UnityEngine.UI"));
        foreach (var type in new[] { "Image", "GraphicRaycaster" })
            Expect(ui.GetType("UnityEngine.UI." + type) != null, type);
        foreach (var property in new[] { "color", "raycastTarget" })
            Expect(ui.GetType("UnityEngine.UI.Graphic").Properties.Any(p => p.Name == property && p.SetMethod != null), property);
        using var canvas = ModuleDefinition.ReadModule(FileOf("UnityEngine.UIModule"));
        void Has(ModuleDefinition module, string typeName, string names)
        {
            var t = module.GetType(typeName);
            foreach (string value in names.Split(' '))
            {
                var key = value.Split('/');
                Expect(t?.Methods.Any(m => m.IsPublic && m.Name == key[0] &&
                    (key.Length == 1 || m.Parameters.Count == int.Parse(key[1]))) == true, typeName + "." + value);
            }
        }
        Has(core, "UnityEngine.Object", "op_Implicit/1 Destroy/1 get_name");
        Has(core, "UnityEngine.GameObject", ".ctor/2 get_transform get_activeInHierarchy SetActive/1 AddComponent/1 GetComponent/1");
        Has(core, "UnityEngine.Component", "get_transform get_gameObject");
        Has(core, "UnityEngine.Transform", "SetParent/2 get_root get_childCount GetChild/1");
        Has(core, "UnityEngine.RectTransform", "set_anchorMin set_anchorMax set_anchoredPosition set_sizeDelta set_pivot");
        Has(core, "UnityEngine.Vector2", ".ctor/2");
        Has(core, "UnityEngine.Resources", "FindObjectsOfTypeAll/1");
        Has(core, "UnityEngine.Events.UnityEvent", "AddListener/1");
        Has(canvas, "UnityEngine.Canvas", "get_renderMode set_sortingOrder");
        Has(ui, "UnityEngine.EventSystems.EventSystem", "get_current");
        Has(ui, "UnityEngine.UI.Image", "get_sprite set_sprite get_type set_type get_pixelsPerUnitMultiplier set_pixelsPerUnitMultiplier");
        Has(ui, "UnityEngine.UI.Graphic", "get_material set_material get_color set_color set_raycastTarget");
        Has(ui, "UnityEngine.UI.Button", "get_onClick");
        Has(ui, "UnityEngine.UI.Selectable", "get_colors set_colors get_spriteState set_spriteState get_transition set_transition get_navigation set_navigation set_targetGraphic");
        Has(ui, "UnityEngine.UI.Navigation", "set_mode");
        Fields("OptionsMenu", "TMPro.TextMeshProUGUI", "FontSetText");
        Fields("DynamicFontText", Text, "FontID");
        Fields("FontSettings", "TMPro.TMP_FontAsset", "FontObject");
        Fields("FontSettings", "UnityEngine.Material", "FontMat");
        Method("FontsManager", "FontSettings", "GetSettingsForID", true, Text);
        Expect(game.AssemblyReferences.Any(a => a.Name == "Unity.TextMeshPro"), "TextMeshPro reference");
        if (File.Exists(FileOf("Unity.TextMeshPro")))
        {
            using var tmp = ModuleDefinition.ReadModule(FileOf("Unity.TextMeshPro"));
            Has(tmp, "TMPro.TMP_Text", "get_font set_font get_fontSharedMaterial set_fontSharedMaterial get_color set_color " +
                "get_fontStyle set_fontStyle set_fontSizeMin set_fontSizeMax set_fontSize set_alignment set_text set_overflowMode " +
                "set_enableAutoSizing set_enableWordWrapping set_richText");
            Expect(tmp.GetType("TMPro.TextMeshProUGUI") != null, "TextMeshProUGUI");
            Console.WriteLine("DESKTOP_TMP_API_PASS");
        }
        Console.WriteLine($"UNITY_API matched={checkedMembers - before}");
        if (missing.Count != 0)
            throw new InvalidDataException("Missing or changed: " + string.Join(", ", missing));
        Console.WriteLine("DESKTOP_API_PASS " + checkedMembers);
    }
}
