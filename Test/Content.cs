// SPDX-License-Identifier: GPL-3.0-only
using Island;
using System.Net;
using System.Text;

public static partial class Tests
{
    static LocalizedString Title(string text) => new() { DefaultText = text, LocalizedText = "中" + text };
    static Actor Custom(string display = "小岛🏝", string second = "private-trait-b") => new()
    {
        CustomCharacter = true, UniqueID = "", CharacterName = Title(display), name = "template",
        PortraitID = "private-portrait-file", CharacterScore = 12,
        CharacterPerks = new()
        {
            new() { UniqueID = "private-trait-a", PerkName = Title("Seafarer"), DifficultyRating = -2 },
            new() { UniqueID = second, PerkName = Title("Coast"), DifficultyRating = 14 }
        }
    };

    static Actor[] Presets() => new[] { Survivor.Hunter, Survivor.Farmer, Survivor.Tourist, Survivor.Mermaid }
        .Select(kind => new Actor
        {
            name = "original", UniqueID = Survivors.Id(kind), CharacterName = Title(kind.ToString()),
            CharacterPerks = new() { new() { UniqueID = kind + "-trait", PerkName = Title("Native perk") } },
            StartingClothes = new[] { new CardData { name = "Clothing", IsEquipment = true } },
            Environment = new CardData { name = kind + "-start", CardType = "Environment" }
        }).ToArray();

    static GuideEntry[] Rows(Game game, Shelf section, Survivor preview = Survivor.Other, GuideEntry parent = null)
    {
        using var index = game.OpenBook(section, preview, parent);
        for (int n = 0; !index.Done && n < 5000; n++) index.Advance();
        if (!index.Done || index.Partial)
            throw new Exception("Book could not finish " + section);
        return index.Entries.ToArray();
    }

    static void ResetContent()
    {
        GameManager.CurrentGamemode = null;
        GameManager.CurrentPlayerCharacter = new Actor { UniqueID = "test_1", name = "Hunter" };
        GameManager.Instance = new GameManager();
        GameLoad.Instance = new GameLoad();
        UniqueIDScriptable.AllUniqueObjects.Clear();
        EncounterPopup.Instance = null;
        GuideManager.GuidePages.Clear();
        GuideManager.Instance = null;
    }

    static async Task CharacterCases()
    {
        ResetContent();
        var root = TempFolder("coop-profiles-").FullName;
        var game = new Game();
        var host = new Session(game, root);
        try
        {
            var original = Presets();
            var save = GameLoad.Instance;
            GameManager.CurrentGamemode = new Gamemode { ModeName = Title("Island"), PlayableCharacters = original };
            var keys = new HashSet<string>();
            Reading Read() => game.Read(Job.Work, 0, false);
            for (int i = 0; i < original.Length; i++)
            {
                var actor = GameManager.CurrentPlayerCharacter = original[i];
                var r = Read();
                Ok(r.Role.Kind == (Survivor)(i + 1) && r.Role.Traits == 1 && r.Character == actor.UniqueID &&
                    r.Who == ((Survivor)(i + 1)).ToString() && keys.Add(game.SaveKey), "preset " + r.Who + " from native ID");
                var preview = Rows(game, Shelf.Character, (Survivor)(i % 3 + 1));
                Ok(preview.Any(e => e.Topic == Topic.Perk) && preview.Any(e => e.Topic == Topic.Equipment) &&
                    preview.Any(e => e.Topic == Topic.Environment) && GameManager.CurrentPlayerCharacter == actor,
                    "starting gear, perk and location preview cannot change the selected character");
            }
            var player = GameManager.CurrentPlayerCharacter = Custom();
            var first = Read();
            string key = game.SaveKey;
            Ok(first.Role is { Kind: Survivor.Custom, Traits: 2, Difficulty: 12 } &&
                first.Who == "小岛🏝" && keys.Add(key), "custom role does not need a template ID");
            Throws(() => game.CheckSave(key, first), "unconfirmed custom character cannot transfer");
            save.AutoSaveGame(false);
            game.CheckSave(key, first);
            player.CharacterPerks.Reverse();
            game.UseLocalized = true;
            var same = Read();
            game.CheckSave(key, same);
            Ok(key == game.SaveKey && first.Who == same.Who, "custom role stays bound across perk reorder and language change");
            using var stream = new MemoryStream();
            await Wire.Write(stream, same, default);
            string packet = Encoding.UTF8.GetString(stream.ToArray());
            Ok(!packet.Contains("private-") && !packet.Contains(key) && !packet.Contains("first-test-slot") && !packet.Contains("Seafarer"),
                "no perk keys, portrait, biography, profile fingerprint or slot sent");
            GameManager.CurrentPlayerCharacter = Custom(second: "other-perk");
            var changed = Read();
            Ok(game.SaveKey != key, "same name with different build uses a different local profile");
            Throws(() => game.CheckSave(game.SaveKey, changed), "wrong saved custom trait list refused");
            GameManager.CurrentPlayerCharacter = Custom();
            GameManager.CurrentPlayerCharacter.PortraitID = "other-portrait";
            Read();
            Ok(game.SaveKey != key, "identically named characters with different portraits are separated");
            GameManager.CurrentPlayerCharacter = Custom();
            var before = Read();
            save.Games[0].MainData.CharacterData.CharacterName = "Someone else";
            Throws(() => game.CheckSave(key, before), "wrong saved name refused");
            save.AutoSaveGame(false);
            var stick = new CardData { UniqueID = Materials.Id(0) };
            UniqueIDScriptable.Registry[stick.UniqueID] = stick;
            GameManager.GiveCard(stick, true);
            host.Begin(bind: IPAddress.Loopback, port: 0);
            host.Tick();
            host.Transfer(Direction.Store, 0);
            await Until(() => { host.Tick(); return host.Board?.Camp?.Stock[0] == 1; });
            Ok(save.Writes == 3 && host.Trade.Pending == null && GameManager.Instance.AllCards.Count == 0,
                "valid native custom snapshot permits exactly one saved deposit");
            GameManager.CurrentPlayerCharacter = Custom(second: "different-build");
            host.Plan(Job.Craft, 1);
            host.Tick();
            Ok(!host.Active && host.Message == "Character changed", "character switch in one slot disconnects before new activity");
            GameManager.CurrentPlayerCharacter = Custom("a<red>\r\n\u202e" + new string('x', 23) + "🏝");
            var cleaned = Read();
            Ok(cleaned != null && cleaned.Who.IndexOfAny(new[] { '<', '>', '\r', '\n', '\u202e' }) < 0 &&
                !char.IsHighSurrogate(cleaned.Who[cleaned.Who.Length - 1]), "labels cannot carry formatting or split emoji");
        }
        finally
        {
            host.Close("end");
            Directory.Delete(root, true);
            ResetContent();
        }
    }

    static void BookCases()
    {
        ResetContent();
        try
        {
            var gm = GameManager.Instance;
            var game = new Game();
            var user = GameManager.CurrentPlayerCharacter = Custom();
            var original = Presets();
            GameManager.CurrentGamemode = new Gamemode { PlayableCharacters = original, ModeName = Title("Island") };
            gm.AllPerks.AddRange(user.CharacterPerks);
            var r = game.Read(Job.Work, 0, false);
            string[] types = { "Item", "Base", "Location", "Event", "Environment", "Weather", "Hand", "Blueprint", "Explorable", "Liquid", "EnvImprovement", "EnvDamage" };
            var all = types.Select(type => new CardData
            {
                UniqueID = Guid.NewGuid().ToString("N"), CardName = Title(type + "-display"), CardType = type
            }).ToArray();
            foreach (var card in all) UniqueIDScriptable.AllUniqueObjects[card.UniqueID] = card;
            var thing = all[0];
            var design = all[7];
            design.BlueprintStages = new[] { new BlueprintStage
            {
                RequiredElements = new[]
                {
                    new BlueprintElement { RequiredCard = thing, RequiredQuantity = 3 },
                    new BlueprintElement { RequiredTabGroup = new CardTabGroup { TabName = Title("Any cord") }, DontSpend = true }
                }
            } };
            design.BlueprintResult = new[] { new CardDrop { DroppedCard = all[1] } };
            design.CardInteractions = new[] { new CardAction { ActionName = Title("Weave") } };
            design.CardTags = new[] { new CardTag { InGameName = Title("Coastal") } };
            gm.AllCards.AddRange(new[]
            {
                new InGameCardBase { CardModel = thing },
                new InGameCardBase { CardModel = thing },
                new InGameCardBase { CardModel = thing, Destroyed = true },
                new InGameCardBase { CardModel = thing, InBackground = true },
                new InGameCardBase { CardModel = all[9], CurrentContainer = new object() },
                new InGameCardBase { CardModel = all[6], CurrentSlotInfo = new SlotInfo { SlotType = "Hand" } }
            });
            gm.BlueprintModelCards.Add(design);
            gm.CurrentWeatherCard = new InGameCardBase { CardModel = all[5] };
            gm.CurrentExplorableCard = new InGameCardBase { CardModel = all[8] };
            gm.LocationCards.Add(new InGameCardBase { CardModel = all[2] });
            gm.UnlockedImprovements.Add(all[10]);
            gm.EncounteredEvents.Add(all[3]);
            gm.AllStats.Add(new InGameStat { StatModel = new GameStat { VisibleInDetailedList = true, GameName = Title("Skill") }, NormalizedVisibleValue = .75f });
            gm.AllStats.Add(new InGameStat { StatModel = new GameStat { GameName = Title("Internal") } });
            var objective = new Objective { JournalObjective = true, UniqueID = "quest", ObjectiveDescription = Title("Find shelter"), CompletionPercent = .35f };
            var hidden = new Objective { JournalObjective = true, UniqueID = "secret", ObjectiveDescription = Title("Hidden") };
            gm.AllObjectives.AddRange(new[] { objective, hidden });
            gm.HiddenObjectives.Add(hidden);
            var fight = new Encounter { EncounterTitle = Title("Defend") };
            EncounterPopup.Instance = new EncounterPopup { OngoingEncounter = true, CurrentEncounter = new InGameEncounter { EncounterModel = fight } };
            foreach (var obj in new UniqueIDScriptable[] { user.CharacterPerks[0], fight, objective, GameManager.CurrentGamemode })
                UniqueIDScriptable.AllUniqueObjects[Guid.NewGuid().ToString("N")] = obj;
            Ok(Rows(game, Shelf.Cards).Select(c => c.Topic).Distinct().Count() == types.Length, "all twelve native card categories browsable");
            Ok(Rows(game, Shelf.Almanac).Length == 4 && Rows(game, Shelf.Perks).Length == 2,
                "non-card definitions and perks read from game collections");
            Ok(Rows(game, Shelf.Ground).Single().Count == 2 && Rows(game, Shelf.Pack).Length == 2,
                "ground stacks exclude destroyed, background, container and hand entries");
            Ok(Rows(game, Shelf.World).Length == 5 && Rows(game, Shelf.Events).Length == 2 && !game.Idle,
                "destinations, weather, improvements, exploration, events and current combat");
            Ok(Rows(game, Shelf.Health).Single().Detail == "75%" && Rows(game, Shelf.Tasks).Single().Detail == "35%",
                "player-facing statuses and visible journal objectives only by default");
            var craft = Rows(game, Shelf.Plans).Single();
            var details = Rows(game, Shelf.Related, parent: craft);
            Ok(details.Single(e => e.Card == thing.UniqueID).OnHand == 2 &&
                details.Single(e => e.Card == thing.UniqueID).Missing == 1,
                "blueprint snapshot shows on-hand quantity and required shortfall without destroyed cards");
            Ok(details.Length == 5 && details.Any(e => e.Topic == Topic.Ingredient && e.Count == 3 && e.Card == thing.UniqueID) &&
                details.Any(e => e.Detail.Contains("keep")) && details.Any(e => e.Topic == Topic.Output) &&
                details.Any(e => e.Topic == Topic.Action) && details.Any(e => e.Topic == Topic.Tag),
                "stage quantities, tools kept, outputs, interactions and tags");
            game.UseLocalized = true;
            Ok(Rows(game, Shelf.Plans).Single().Title.StartsWith("中"), "book uses in-game localized labels");
            Ok(gm.Calls == 0 && GameLoad.Instance.Writes == 0 && GameManager.CurrentPlayerCharacter == user &&
                gm.DayTimePoints == 8 && r.Role.Kind == Survivor.Custom, "browsing does not mutate vanilla state or advance time");
            for (int i = 0; i < 1600; i++)
            {
                var card = new CardData { UniqueID = Guid.NewGuid().ToString("N"), name = "Entry " + i };
                UniqueIDScriptable.AllUniqueObjects.Add(card.UniqueID, card);
            }
            using var batch = game.OpenBook(Shelf.Cards);
            batch.Advance();
            Ok(batch.Checked <= 96 && !batch.Done, "large registry is processed in small main-thread slices");
            UniqueIDScriptable.AllUniqueObjects.Add("late", new CardData { name = "Late" });
            for (int n = 0; !batch.Done && n < 100; n++) batch.Advance();
            Ok(batch.Partial && batch.Done && Rows(game, Shelf.Cards).Length == 1613,
                "dictionary change stops the current scan and allows a fresh complete listing");
        }
        finally { ResetContent(); }
    }
}
