// SPDX-License-Identifier: GPL-3.0-only
namespace Island;
// Game object identifiers verified against the local v1.05ac build. No game data is packaged.
public static class Materials
{
    static readonly (string Label, string Id)[] list ={
        ("Sticks","fa8834c3111a71f47bdd23d66b33cf61"),
        ("Stone","a7384e5147b23a642809451cc4ef24fb"),
        ("Rope","a7a58aa687df66e47a42fc13e0fdbeaa"),
        ("Wood","692afc638c39e32428629da58f56136a"),
        ("StickLong","3db4c94184af274409f0d3eb16870f64"),
        ("Fibers","b8885e78517570b4293c573871625e11"),
        ("CordFiber","f6e8281ffa0e6eb4b8bf1dc5e5ae1338"),
        ("Flint","bef002cfd45b3e8459864746f403cf73"),
        ("FlintSlab","a8fdecfe43cf8f840897116bb29f73af"),
        ("Clay","68c14d265ea6c874ba79444d2e1ef7b3"),
        ("MudBrick","6c2001f42a960db4583cdd65a47ecf3c"),
        ("Sand","987a882fd497dd149bb7f8e4c1324cd3"),
        ("Plank","57460207bbf77fa4fb6720aed5d84851"),
        ("Charcoal","51c751469bd15ce46804e399479d1764"),
        ("CoconutHusk","66b81b40ef1c4404687fea957ff064c0"),
        ("LeavesDry","87a27097d8342834285831ac33d41c55"),
        ("Ash","65f9b26c048cd474d9fb14d1c9e46754"),
        ("Bones","674b640f46671f1418af4559b259b442"),
        ("BoneSplinters","2e861775681258a4c9a625d42faac1e9"),
        ("Feathers","ac7fa8419b608d54fa2002aa589d3f94"),
        ("StoneHeavy","8695a7aa22521aa45be582d3c1558f78"),
        ("WoodShavings","da61c004e1fc3a44b909a56ddded9189"),
        ("Salt","6f08b1d874665a848829d9dc52f73008"),
        ("PalmFronds","2691da3e9a1ec404480676dbd56bb2f6"),
        ("LeafBed","9184469fbdbb00b4285a33ef55496d9c"),
        ("BedRustic","1010f586b0571af4bac35f48ed42e05f"),
        ("BedWooden","0c3516c0a8a0a3849bffa69d858111f7"),
        ("Hammock","38013ed9eeb5c684da9ca7ecc46ee45b"),
        ("ChairPlaced","3a9ca5994f8fbd943a522670218663e3"),
        ("Loom","dba44fba7e38acd41bee325d28cd455e"),
        ("ShelteredLeafBed","5afd12f21090ba748adac85deeae91f4"),
    };
    // The original 31 indices are immutable so existing journals still replay.
    // Other plain items travel by their complete game ID, never by registry order.
    public const int Additional = -1;
    public static bool Valid(int item, string? extra) =>
        item == Additional ? Goal.CardId(extra) && extra != "00000000000000000000000000000000" && Index(extra!) < 0 :
        item >= 0 && item < Count && extra == null;
    internal static string Key(int item, string? extra) => extra ?? Id(item);
    public static bool Facility(int item) => item >= 24 && item < list.Length;
    // The original placed furniture uses Location in both v1.05ac enums.
    // Only the seven listed IDs are candidates. Travel destinations are never accepted.
    public static string Type(int item) => Facility(item) ? "Location" : "Item";
    public static int Count => list.Length;
    public static string Label(int n) => list[n].Label;
    public static string Id(int n) => list[n].Id;
    static readonly Dictionary<string, int> byId = list.Select((entry, i) => (entry.Id, i))
        .ToDictionary(x => x.Id, x => x.i, StringComparer.OrdinalIgnoreCase);
    public static int Index(string id) => byId.TryGetValue(id, out var i) ? i : -1;
}
