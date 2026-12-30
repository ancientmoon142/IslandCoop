// SPDX-License-Identifier: GPL-3.0-only
using System.Reflection;
using System.Text;
namespace Island;

// Private local binding. File names and the save slot never go on the wire.
public sealed partial class Game
{
    Type? savesType;
    public string? SaveKey
    {
        get; private set;
    }
    public int Slot { get; private set; } = -1;
    object? saveOwner;
    MethodInfo? saveCall;
    public bool CanSave => SaveKey != null && saveOwner != null && saveCall != null;
    string StateName(object manager)
    {
        string publicName = Text(manager, "CurrentState");
        return publicName.Length == 0 ? Text(manager, "CurrentGameState") : publicName;
    }
    (object Owner, object File, int Index, string Key, MethodInfo Call)? SlotData(string role)
    {
        savesType ??= Find("GameLoad");
        var owner = Get(savesType, "Instance");
        if (owner == null || Get(owner, "CurrentGameDataIndex") is not int index || index is < 0 or > 1024)
            return null;
        var file = Elements(Get(owner, "Games"), 1024).SingleOrDefault(s => Get(s, "SlotIndex") is int n && n == index);
        string filename = Text(file, "FileName");
        if (file == null || filename.Length is < 1 or > 512)
            return null;
        string localRole = role == "custom" ? "custom/" + CharacterStamp : role;
        string input = string.Concat("IslandCoop/1|", index.ToString(System.Globalization.CultureInfo.InvariantCulture), "|", filename, "|", localRole);
        string key = Compat.Digest(Encoding.UTF8.GetBytes(input));
        var call = savesType!.GetMethod("AutoSaveGame", BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(bool) }, null);
        if (call?.ReturnType != typeof(bool))
            return null;
        return (owner, file, index, key, call);
    }
    void BindSave(string role)
    {
        try
        {
            var local = SlotData(role);
            if (local == null)
                return;
            Slot = local.Value.Index;
            SaveKey = local.Value.Key;
            saveOwner = local.Value.Owner;
            saveCall = local.Value.Call;
        }
        catch { /* Non-writing co-op still works when a save slot is unavailable. */ }
    }
    public void CheckSave(string key, Reading r)
    {
        var slot = SlotData(r.Character);
        if (!CanSave || SaveKey != key || !Ready() || slot == null || slot.Value.Key != key)
            throw new Refused("Save slot unavailable");
        object? snapshot = Get(slot.Value.File, "MainData");
        if (snapshot == null || Get(snapshot, "CurrentCardsData") == null)
            throw new Refused("Save your game first");
        VerifyCharacter(snapshot, r);
    }
    object SavedBoard(string key, Reading r)
    {
        var post = SlotData(r.Character);
        if (post == null || post.Value.Key != key || gm == null)
            throw new Refused("Save changed during move");
        object snapshot = Get(post.Value.File, "MainData") ?? throw new Refused("Saved snapshot unavailable");
        if (Int(snapshot, "CurrentDay") != Int(gm, "CurrentDay") ||
           Int(snapshot, "CurrentDayTimePoints") != Int(gm, "DayTimePoints") ||
           r.Scale > 1 && Int(snapshot, "CurrentMiniTicks") != Int(gm, "CurrentMiniTicks") ||
           Int(snapshot, "CurrentTravelIndex") != Int(gm, "CurrentTravelIndex"))
            throw new Refused("Saved clock or route mismatch");
        VerifyCharacter(snapshot, r);
        string savedArea = Text(Get(snapshot, "CurrentEnvironmentCard"), "CardID");
        if (savedArea.Length > 0 && !savedArea.Equals(Text(Get(gm, "CurrentEnvironment"), "UniqueID"), StringComparison.OrdinalIgnoreCase))
            throw new Refused("Saved area mismatch");
        return Need(snapshot, "CurrentCardsData");
    }
    int CountSaved(object saved, int item, string? extra)
    {
        int count = 0;
        foreach (var card in Elements(saved, 12000))
        {
            if (!StringComparer.OrdinalIgnoreCase.Equals(Text(card, "CardID"), Materials.Key(item, extra)) || Flag(card, "NotYetCreated"))
                continue;
            string slot = Text(Get(card, "SlotInformation"), "SlotType");
            if (slot.Length == 0)
                throw new Refused("Missing saved card slot");
            if (slot == Materials.Type(item))
                count++;
        }
        return count;
    }
    int BoardCount(int item, string? extra)
    {
        int count = 0;
        foreach (var card in Elements(Need(gm!, "AllCards"), 12000))
        {
            if (Flag(card, "Destroyed") || Flag(card, "InBackground") || Flag(card, "IsInventoryCard") || Get(card, "CurrentContainer") != null)
                continue;
            if (StringComparer.OrdinalIgnoreCase.Equals(Text(Get(card, "CardModel"), "UniqueID"), Materials.Key(item, extra)) &&
                Text(Get(card, "CurrentSlotInfo"), "SlotType") == Materials.Type(item))
                count++;
        }
        return count;
    }
    public void CheckEvidence(TransferMark mark, Reading r)
    {
        if (mark.Clock == r.Clock && mark.Site == r.Site && CountSaved(SavedBoard(mark.Key, r), mark.Item, mark.Extra) != mark.SavedCount)
            throw new Refused("Saved stock changed - check backup");
    }
    public int SaveMove(string key, Reading r, int item, string? extra = null)
    {
        CheckSave(key, r);
        if (!Materials.Valid(item, extra)) throw new Refused("Unverified item model");
        int actual = BoardCount(item, extra);
        if (saveCall!.Invoke(saveOwner, new object[] { false }) is not true)
            throw new Refused("Game save failed");
        int saved = CountSaved(SavedBoard(key, r), item, extra);
        if (saved != actual)
            throw new Refused("Saved stock mismatch");
        return saved;
    }
}
public sealed record TransferMark(
    [property: JsonRequired] string Key,
    [property: JsonRequired] long Clock,
    [property: JsonRequired] Guid Token,
    [property: JsonRequired] string Site,
    [property: JsonRequired] int Item,
    [property: JsonRequired] int SavedCount, string? Extra = null);
