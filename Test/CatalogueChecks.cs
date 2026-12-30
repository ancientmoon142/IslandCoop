// SPDX-License-Identifier: GPL-3.0-only
using Island;
using System.Reflection;

public static partial class Tests
{
    static Definition[] LoadCatalogue(string input)
    {
        ResetContent();
        GuideManager.Instance = new GuideManager();
        if (input == null || input.Length > 32 * 1024 * 1024) throw new InvalidDataException();
#if ISLAND_DESKTOP
        var records = Newtonsoft.Json.JsonConvert.DeserializeObject<Definition[]>(input);
#else
        var records = System.Text.Json.JsonSerializer.Deserialize<Definition[]>(input, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
#endif
        var objects = records.ToDictionary(r => r.Key, r => r.Model());
        foreach (var item in records) item.Connect(objects);
        return records;
    }

    static async Task RunCatalogue()
    {
        var records = LoadCatalogue(Console.ReadLine());
        var walk = WalkNotebook();
        var index = UniqueIDScriptable.AllUniqueObjects;
        var source = typeof(GuideEntry).GetProperty("Source", BindingFlags.NonPublic | BindingFlags.Instance);
        var explain = typeof(Game).GetMethod("Explain", BindingFlags.NonPublic | BindingFlags.Instance);
        var caption = typeof(Overlay).GetMethod("Caption", BindingFlags.NonPublic | BindingFlags.Static);
        var game = new Game();
        void Require(bool condition, string reason)
        {
            if (!condition) throw new InvalidDataException("Content mismatch " + reason);
        }
        for (int i = 0; i < Materials.Count; i++)
            Require(index.TryGetValue(Materials.Id(i), out var card) && card is CardData model && model.CardType == Materials.Type(i),
                "classic item " + i);
        var choices = GameManager.CurrentGamemode.PlayableCharacters;
        Require(choices.Length == 4 && choices.Select(a => Survivors.Identify(a.UniqueID, false, "")).OrderBy(v => v)
            .SequenceEqual(new[] { Survivor.Hunter, Survivor.Farmer, Survivor.Tourist, Survivor.Mermaid }), "playable presets");
        var perks = GameManager.Instance.AllPerks;
        int expected = index.Values.OfType<CardData>().Sum(c => c.BlueprintStages.Sum(s => s.RequiredElements.Length));
        int liquids = index.Values.OfType<CardData>().Sum(c => c.BlueprintStages.Sum(s => s.RequiredElements.Count(e => e.RequiredLiquidContent.IsActive)));
        int articles = GuideManager.Instance.AllEntries.Count, pages = GuideManager.GuidePages.Count;
        int total = 0, goals = 0, links = 0, actions = 0, outcomes = 0, noteCount = 0;
        int actionCount = records.Sum(r => r.Actions.Length);
        int resultLinks = records.SelectMany(r => r.Actions).Sum(a =>
            a.Cards.Length + a.Tags.Length + a.Drops.Sum(d => d.Items.Length + (d.Liquid == null ? 0 : 1) + (d.Encounter == null ? 0 : 1)));
        foreach (bool chinese in new[] { false, true })
        {
            game.UseLocalized = chinese;
            foreach (var actor in choices)
            {
                GameManager.CurrentPlayerCharacter = actor;
                var reading = game.Read(Job.Work, 0, false);
                var kind = Survivors.Identify(actor.UniqueID, false, "");
                Require(reading?.Role?.Kind == kind, "preset identity");
                var preview = Rows(game, Shelf.Character, kind);
                Require(preview.Count(r => r.Topic == Topic.Perk) == actor.CharacterPerks.Count, "preset perks");
            }
            var cards = Rows(game, Shelf.Cards);
            var others = Rows(game, Shelf.Almanac);
            var notes = Rows(game, Shelf.Notes);
            var traits = Rows(game, Shelf.Perks);
            Require(cards.Length == index.Values.OfType<CardData>().Count(), "cards " + cards.Length);
            Require(cards.Select(r => r.Card).Distinct().Count() == cards.Length, "card identifiers");
            Require(others.Length + cards.Length == index.Count, "other definitions " + others.Length);
            Require(notes.Length == articles + pages, "guide " + notes.Length);
            Require(traits.Length == perks.Count, "traits");
            using (var draft = game.OpenBook(Shelf.Draft, plan: perks.Select(p => p.UniqueID).ToArray()))
            {
                for (int i = 0; !draft.Done && i < 2000; ++i) draft.Advance();
                Require(draft.Done && !draft.Partial && draft.Entries.Select(t => t.Title).SequenceEqual(traits.Select(t => t.Title)),
                    "perk plan round trip");
            }
            int matched = 0, fluid = 0;
            void Display(string text)
            {
                var label = (string)caption.Invoke(null, new object[] { text, chinese });
                Require(!string.IsNullOrWhiteSpace(label) && label.IndexOfAny(new[] { '\u00b7', '\u3002', '/', '\u2022' }) < 0,
                    "label sanitization");
            }
            foreach (var row in cards.Concat(others).Concat(notes))
            {
                ++total;
                Display(row.Title);
                Display((string)explain.Invoke(game, new object[] { row }));
                var related = Rows(game, Shelf.Related, parent: row);
                links += related.Length;
                foreach (var child in related)
                {
                    Display(child.Title + " " + child.Detail);
                    if (child.Topic != Topic.Action) continue;
                    actions++;
                    var children = Rows(game, Shelf.Related, parent: child);
                    foreach (var result in children) Display(result.Title + " " + result.Detail);
                    outcomes += children.Length;
                }
                if (source.GetValue(row) is CardData card)
                {
                    Require(card.UniqueID == row.Card && row.Topic.ToString() == card.CardType, "card type");
                    Require(related.Count(c => c.Topic == Topic.Tag) == card.CardTags.Length + card.EquipmentTags.Length,
                        "equipment or card tags");
                    Require(related.Count(c => c.Topic == Topic.Output) == card.BlueprintResult.Count(d => d.DroppedCard != null),
                        "recipe result");
                    var ingredients = related.Where(e => e.Topic == Topic.Ingredient || e.Topic == Topic.Condition).ToArray();
                    int i = 0;
                    foreach (var element in card.BlueprintStages.SelectMany(s => s.RequiredElements))
                    {
                        Require(i < ingredients.Length, "missing recipe row");
                        var ingredient = ingredients[i++];
                        Require(ingredient.Topic == Topic.Ingredient && ingredient.Card == element.RequiredCard?.UniqueID &&
                            ingredient.Count == Math.Max(0, element.RequiredQuantity), "ingredient identity or quantity");
                        if (ingredient.Card == null || ingredient.Count == 0)
                            Require(ingredient.Missing == null, "ambiguous quantity");
                        matched++;
                        if (!element.RequiredLiquidContent.IsActive) continue;
                        Require(i < ingredients.Length && ingredients[i].OnHand == null, "liquid condition");
                        var range = element.RequiredLiquidContent.RequiredQuantity;
                        if (range.x > 0)
                            Require((ingredients[i].Title + ingredients[i].Detail).Contains(range.x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)),
                                "liquid quantity");
                        i++;
                        fluid++;
                    }
                    Require(i == ingredients.Length, "unexpected additional recipe rows");
                }
                else if (source.GetValue(row) is GuideRecord article)
                    Require(related.Length == article.AssociatedCards.Count + article.AssociatedStats.Count +
                        article.RelatedEntries.Count + (article.ExplicitPage == null ? 0 : 1), "article links");
                else if (source.GetValue(row) is ContentPage sheet)
                {
                    var pieces = sheet.Sections.SelectMany(section => section.Entries).ToArray();
                    Require(related.Length == 0, "hidden content");
                    foreach (var piece in pieces) piece.CanShow = true;
                    var visible = Rows(game, Shelf.Related, parent: row);
                    Require(visible.Count(e => e.Topic == Topic.Journal) == pieces.Count(e => e.RelatedObjective != null),
                        "linked journal goals");
                    foreach (var note in visible) Display((string)explain.Invoke(game, new object[] { note }));
                    noteCount += pieces.Length;
                    foreach (var piece in pieces) piece.CanShow = false;
                }
                var goal = new Goal(Guid.NewGuid(), (Intent)(goals % 5), row.Topic, row.Title, 1 + goals % 99, row.Card);
                var outgoing = R() with { Target = goal };
                Room.Check(outgoing);
                using var wire = new MemoryStream();
                await Wire.Write(wire, outgoing, default);
                wire.Position = 0;
                var received = await Wire.Read<Reading>(wire, default);
                Room.Check(received);
                Require(received.Target == goal, "goal transfer");
                goals++;
            }
            Require(matched == expected && fluid == liquids, "recipe and liquid totals");
        }
        Require(actions == actionCount * 2, "action coverage " + actions + " of " + (actionCount * 2));
        Require(outcomes == resultLinks * 2, "action result coverage " + outcomes + " of " + (resultLinks * 2));
        Require(GameLoad.Instance.Writes == 0 && GameManager.Instance.Calls == 0, "unexpected save or game action");
        // Exercise all fixed supply IDs one at a time. Model only the two verified
        // flags here. The live game has additional exclusion checks.
        int furniture = 0, supplies = 0, blocked = 0;
        var gm = GameManager.Instance;
        var save = GameLoad.Instance;
        var current = game.Read(Job.Work, 0, false);
        for (int slot = 0; slot < Materials.Count; slot++)
        {
            bool facility = Materials.Facility(slot);
            if (facility) ++furniture;
            gm.AllCards.Clear();
            var model = (CardData)index[Materials.Id(slot)];
            gm.AllCards.Add(new InGameCardBase
            {
                CardCreationIndex = ++gm.Index, CardModel = model,
                CurrentSlotInfo = new SlotInfo { SlotType = Materials.Type(slot) }
            });
            if (facility) Require(game.Observe()?.Buildings is { } label && label != "-", "missing location furniture");
            Require(!game.Inventory(true).Any(), "classic item in additional warehouse");
            if (model.UniqueOnBoard || model.UsageDurability.Active)
            {
                Require(!game.Inventory().Any(), "protected supply admitted");
                ++blocked;
                continue;
            }
            save.AutoSaveGame(false);
            var remove = game.Inspect(slot, Direction.Store);
            Require(remove.Count == 1, "supply not identified");
            game.Execute(remove, Direction.Store);
            Require(game.Observed(remove, Direction.Store) && game.SaveMove(game.SaveKey, current, slot) == 0,
                "supply removal was not saved");
            var add = game.Inspect(slot, Direction.Take);
            game.Execute(add, Direction.Take);
            Require(game.Observed(add, Direction.Take) && game.SaveMove(game.SaveKey, current, slot) == 1,
                "supply receipt was not saved");
            ++supplies;
        }
        Require(furniture == 7 && supplies + blocked == Materials.Count, "supply coverage");
        Require(walk.Entries == total && walk.Descriptions == total && walk.Pages >= total &&
            walk.Chapters == (int)Shelf.Related * 2, "incomplete notebook traversal");
        var profiles = CheckCatalogueProfiles();
        Console.WriteLine("CATALOGUE_PASS registered=" + index.Count + " cards=" + index.Values.OfType<CardData>().Count() +
            " presets=" + choices.Length + " perks=" + perks.Count + " articles=" + articles + " pages=" + pages +
            " stages=" + index.Values.OfType<CardData>().Sum(c => c.BlueprintStages.Length) + " requirements=" + expected +
            " liquids=" + liquids + " languages=2 rows=" + total + " links=" + links + " actions=" + actionCount + " resultLinks=" + resultLinks + " notes=" + noteCount / 2 +
            " goalRoundTrips=" + goals + " furniture=" + furniture + " supplies=" + supplies + " blocked=" + blocked +
            " profiles=" + profiles.Profiles + " rejections=" + profiles.Rejections +
            " notebook=" + walk.Entries + " descriptions=" + walk.Descriptions + " notePages=" + walk.Pages +
            " taps=" + walk.Taps + " chapters=" + walk.Chapters);
    }
}
