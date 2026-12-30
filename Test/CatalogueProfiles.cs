// SPDX-License-Identifier: GPL-3.0-only
using Island;

public static partial class Tests
{
    // These combinations test local profile isolation. They say nothing about
    // which sets the game permits, nor do they change any actual save.
    static (int Profiles, int Rejections) CheckCatalogueProfiles()
    {
        var game = new Game();
        var save = GameLoad.Instance = new GameLoad();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        GameManager.Instance.AllCards.Clear();
        var perks = GameManager.Instance.AllPerks;
        if (perks.Count is < 3 or > 256) throw new InvalidDataException("Unexpected test perk count");
        int rejected = 0, profiles = 0;

        Reading Read() => game.Read(Job.Work, 0, false) ?? throw new InvalidDataException("Profile unreadable");
        void NewProfile()
        {
            if (string.IsNullOrEmpty(game.SaveKey) || !keys.Add(game.SaveKey))
                throw new InvalidDataException("Profile collision");
        }
        void Reject(string key, Reading reading)
        {
            try { game.CheckSave(key, reading); }
            catch (Refused) { ++rejected; return; }
            throw new InvalidDataException("Mismatched profile was accepted");
        }
        var presets = GameManager.CurrentGamemode.PlayableCharacters;
        foreach (var actor in presets)
        {
            GameManager.CurrentPlayerCharacter = actor;
            var sample = Read();
            NewProfile();
            if (sample.Role.Kind != Survivors.Identify(actor.UniqueID, false, "") ||
                sample.Role.Traits != actor.CharacterPerks.Count || !save.AutoSaveGame(false))
                throw new InvalidDataException("Preset snapshot");
            game.CheckSave(game.SaveKey, sample);
        }

        void Inspect(params CharacterPerk[] traits)
        {
            var actor = GameManager.CurrentPlayerCharacter = Custom("同名角色");
            actor.CharacterPerks = traits.ToList();
            actor.CharacterScore = traits.Sum(t => t.DifficultyRating);
            game.UseLocalized = false;
            var original = Read();
            string key = game.SaveKey;
            NewProfile();
            if (original.Role.Kind != Survivor.Custom || original.Who != "同名角色" ||
                original.Role.Traits != traits.Length || original.Role.Difficulty != actor.CharacterScore)
                throw new InvalidDataException("Custom profile mismatch");
            Reject(key, original); // Still looking at the previous saved snapshot.
            if (!save.AutoSaveGame(false)) throw new InvalidDataException("Profile snapshot");
            game.CheckSave(key, original);
            actor.CharacterPerks.Reverse();
            game.UseLocalized = true;
            var same = Read();
            if (game.SaveKey != key || same.Role != original.Role || same.Who != original.Who)
                throw new InvalidDataException("Unstable profile after reorder or language change");
            game.CheckSave(key, same);

            string portrait = actor.PortraitID;
            actor.PortraitID = "different-portrait";
            var other = Read();
            NewProfile();
            Reject(game.SaveKey, other);

            actor.PortraitID = portrait;
            save.CurrentGameDataIndex = 1;
            Read();
            NewProfile();
            Reject(key, original);
            save.CurrentGameDataIndex = 0;
            var returned = Read();
            if (game.SaveKey != key || returned.Role != original.Role)
                throw new InvalidDataException("Unstable profile after slot switch");
            game.CheckSave(key, returned);
            ++profiles;
        }

        Inspect();
        for (int i = 0; i < perks.Count; ++i)
        {
            Inspect(perks[i]);
            for (int j = 0; j < i; ++j) Inspect(perks[i], perks[j]);
        }
        Inspect(perks.ToArray());
        if (profiles != 2 + perks.Count + perks.Count * (perks.Count - 1) / 2 ||
            save.Writes != profiles + presets.Length || rejected != 3 * profiles ||
            keys.Count != rejected + presets.Length)
            throw new InvalidDataException("Incomplete custom profile tests");
        return (profiles, rejected);
    }
}
