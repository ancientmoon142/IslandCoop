// SPDX-License-Identifier: GPL-3.0-only
using Island;

public static partial class Tests
{
    static void PlanCases()
    {
        ResetContent();
        string root = TempFolder("coop-plan-").FullName;
        string path = Path.Combine(root, "character-plan.json");
        var state = new Session(new Game(), root);
        try
        {
            string id = Guid.NewGuid().ToString("N"), second = Guid.NewGuid().ToString("N");
            var hunter = Presets()[0];
            var primary = hunter.CharacterPerks[0];
            primary.UniqueID = id;
            primary.DifficultyRating = -3;
            primary.StartUnlocked = true;
            var other = new CharacterPerk { UniqueID = second, PerkName = Title("Craft"), DifficultyRating = 8 };
            GameManager.CurrentGamemode = new Gamemode { PlayableCharacters = new[] { hunter } };
            GameManager.Instance.AllPerks.AddRange(new[] { primary, other });
            var original = GameManager.CurrentPlayerCharacter = Custom();
            var overlay = new Overlay(state);
            void Pick(string label)
            {
                for (int n = 0; n < 300 && state.Book is { Done: false }; n++) state.Tick();
                UnityEngine.GUI.Click = label;
                overlay.Draw();
                if (UnityEngine.GUI.Click != null) throw new Exception("Plan control missing " + label);
            }
            Pick("Coop");
            state.Tick();
            Pick("Island guide");
            Pick("Survivors");
            Pick("Hunter");
            Pick("Copy perks");
            Ok(state.PerkIds.Count == 0 && !File.Exists(path), "preview requires confirmation before replacing a local plan");
            Pick("Replace plan");
            Ok(state.PerkIds.Single() == id && state.Book.Section == Shelf.Draft, "copy preset into a local build plan");
            Pick("Add perks");
            Pick("Craft");
            Pick("Add to plan");
            Pick("Back");
            Pick("Back");
            Pick("Perk sum 5");
            Ok(state.PerkIds.SequenceEqual(new[] { id, second }) && !other.Complete && !other.StartUnlocked &&
                GameManager.CurrentPlayerCharacter == original && GameLoad.Instance.Writes == 0,
                "add and total perks without changing unlocks or current character");
            var restart = new Session(new Game(), root);
            Ok(restart.PerkIds.SequenceEqual(state.PerkIds) && !File.ReadAllText(path).Contains("Craft") &&
                !File.ReadAllText(path).Contains("private"), "plan survives restart with identifiers only");
            Ok(!state.SetPerks(new[] { id, id }) && !state.TogglePerk("../missing") &&
                !state.SetPerks(Enumerable.Repeat(id, 513)) && state.PerkIds.Count == 2, "invalid and oversized plans leave the previous list intact");
            Pick("Craft");
            Pick("Remove from plan");
            Ok(state.PerkIds.Single() == id, "unselect one perk");
            GameManager.Instance.AllPerks.Clear();
            Pick("Refresh");
            Pick("Missing perk");
            Pick("Remove from plan");
            Ok(state.PerkIds.Count == 0, "a missing add-on perk can still be removed");
            state.TogglePerk(id);
            Pick("Refresh");
            Pick("Clear");
            Pick("Clear plan");
            Ok(new Session(new Game(), root).PerkIds.Count == 0, "clear persists only after local confirmation");
            state.Close("before new game");
            GameManager.Instance = null;
            GameManager.CurrentPlayerCharacter = null;
            UniqueIDScriptable.AllUniqueObjects[id] = primary;
            UniqueIDScriptable.AllUniqueObjects[second] = other;
            state = new Session(new Game(), root);
            overlay = new Overlay(state);
            Pick("Coop");
            state.Tick();
            Pick("Island guide");
            Pick("Survivors");
            Pick("Hunter");
            Pick("Copy perks");
            Pick("Replace plan");
            Pick("Add perks");
            Pick("Craft");
            Pick("Add to plan");
            Pick("Back");
            Pick("Back");
            state.ClearSignal();
            state.Tick();
            Pick("Perk sum 5");
            Ok(state.Current == null && !state.Active && GameManager.Instance == null &&
                state.PerkIds.SequenceEqual(new[] { id, second }) && GameLoad.Instance.Writes == 0,
                "before loading a save browse static presets and add registered perks without a live game");
            GameManager.CurrentPlayerCharacter = original;
            GameManager.Instance = new GameManager();
            state.ClearSignal();
            state.Tick();
            Ok(state.Book == null && state.Current != null && state.PerkIds.Count == 2,
                "entering a save closes the menu snapshot and preserves the plan");
            File.WriteAllText(path, "{broken");
            var damaged = new Session(new Game(), root);
            Ok(!damaged.TogglePerk(second) && damaged.PlanUnavailable && File.ReadAllText(path) == "{broken",
                "an unreadable plan cannot be silently overwritten");
            var memory = new Session(new Game());
            Ok(memory.PlanInMemory && memory.TogglePerk(second) && memory.PerkIds.Single() == second, "temporary plan without a writable path");
        }
        finally
        {
            state.Close("end");
            Directory.Delete(root, true);
            ResetContent();
        }
    }
}
