// SPDX-License-Identifier: GPL-3.0-only
using Island;

public static partial class Tests
{
    static void FieldNotesCases()
    {
        ResetContent();
        var session = new Session(new Game());
        var overlay = new Overlay(session);
        try
        {
            var gm = GameManager.Instance;
            var design = new CardData { UniqueID = Guid.NewGuid().ToString("N"), CardType = "Blueprint", CardName = Title("Basket") };
            var liquid = new CardData { UniqueID = Guid.NewGuid().ToString("N"), CardType = "Liquid", CardName = Title("Rainwater") };
            var reed = new CardData { UniqueID = Guid.NewGuid().ToString("N"), CardName = Title("Reeds") };
            var other = new CardData { UniqueID = Guid.NewGuid().ToString("N"), CardName = Title("Extra") };
            var action = new CardAction
            {
                ActionName = Title("Test craft"),
                ActionDescription = Title("Closed local note"),
                CompatibleCards = new CardInteractionTrigger { TriggerCards = new[] { reed } },
                ProducedCards = new[] { new CardsDropCollection
                {
                    DroppedEncounter = new Encounter { EncounterTitle = Title("Encounter") },
                    DroppedCards = new[] { new CardDrop { DroppedCard = other, Quantity = new DropAmount { x = 2, y = 4 } } }
                } }
            };
            gm.AllSelfActions.Add(new SelfTriggeredAction { name = "Triggered", Actions = new[] { action } });
            design.BlueprintStages = new[] { new BlueprintStage { RequiredElements = new[]
            {
                new BlueprintElement
                {
                    RequiredCard = reed, RequiredQuantity = 1,
                    RequiredLiquidContent = new LiquidContentCondition { IsActive = true, RequiredLiquid = liquid }
                }
            } } };
            design.BlueprintResult = new[] { new CardDrop { DroppedCard = other, Quantity = new DropAmount { x = 3, y = 3 } } };
            gm.PurchasableBlueprintCards.Add(design);
            gm.AllBlueprintModels.Add(design);
            gm.DefaultGuide = new ContentDisplayer();
            gm.DefaultGuide.AllPages.Add(new ContentPage
            {
                PageTitle = Title("New page"),
                Sections = new[] { new ContentSection
                {
                    Entries = new[]
                    {
                        new PieceOfInfo { Title = Title("First note"), Content = Title("<b>Visible</b>\u00b7\u3002 / " + new string('文', 200)), CanShow = true },
                        new PieceOfInfo { Title = Title("Hidden note"), CanShow = false }
                    }
                } }
            });
            gm.Journal = new ContentDisplayer();
            gm.Journal.AllPages.Add(new ContentPage { PageTitle = Title("Log page") });
            var game = session.Game;
            game.Read(Job.Work, 0, false);
            var page = Rows(game, Shelf.Notes);
            Ok(page.Length == 2 && page[0].Title == "Log page" && page[1].Detail == "Guide", "active journal and default guide sections");
            var notes = Rows(game, Shelf.Related, parent: page[1]);
            Ok(notes.Single().Title == "First note", "locked note content remains hidden");
            var index = GuideManager.Instance = new GuideManager();
            GuideManager.GuidePages.Add(gm.Journal.AllPages[0]);
            var entry = new GuideRecord { OverrideTitle = Title("Fishing tips"), OverrideDescription = Title("A guide note"),
                ExplicitPage = gm.Journal.AllPages[0] };
            entry.AssociatedCards.Add(reed);
            entry.AssociatedStats.Add(new GameStat { GameName = Title("Skill") });
            entry.RelatedEntries.Add(new GuideRecord { OverrideTitle = Title("Links") });
            index.AllEntries.Add(entry);
            var guide = Rows(game, Shelf.Notes);
            var details = Rows(game, Shelf.Related, parent: guide.Last());
            Ok(guide.Length == 3 && guide.Last().Title == "Fishing tips" && details.Length == 4 &&
               details.Any(e => e.Card == reed.UniqueID) && details.Any(e => e.Title == "Skill") &&
               details.Any(e => e.Title == "Links") && details.Any(e => e.Title == "Log page"),
               "native guide index links cards, stats, articles and pages without duplicate page listings");
            var activities = Rows(game, Shelf.Actions);
            Ok(activities.Length == 2 && activities.Any(e => e.Title == "Rest"), "time actions and conditional game actions");
            var links = Rows(game, Shelf.Related, parent: activities.Single(e => e.Title == "Test craft"));
            Ok(links.Any(e => e.Topic == Topic.Ingredient && e.Card == reed.UniqueID) &&
                links.Any(e => e.Topic == Topic.Encounter) && links.Any(e => e.Topic == Topic.Output && e.Detail.Contains("2 to 4")),
                "action shows card combinations, possible encounter and variable yield");
            var research = Rows(game, Shelf.Plans).Single();
            var recipe = Rows(game, Shelf.Related, parent: research);
            Ok(research.Detail == "Research" && recipe.Any(e => e.Card == liquid.UniqueID && e.OnHand == null && e.Detail.Contains("Liquid")) &&
                recipe.Any(e => e.Topic == Topic.Output && e.Count == 3), "research, required liquid and fixed output quantities");
            using (var partial = game.OpenBook(Shelf.Cards))
            {
                for (int i = 0; i < 50 && !partial.Done; i++) partial.Advance();
                Ok(partial.Done && partial.Partial && partial.Entries.Single().Title == "Basket", "unavailable registry falls back to native lists without duplicate cards");
            }
            void Pick(string label)
            {
                for (int i = 0; !((session.Book?.Done) ?? true) && i < 50; ++i) session.Tick();
                UnityEngine.GUI.Click = label;
                overlay.Draw();
                if (UnityEngine.GUI.Click != null) throw new Exception("Guide label missing " + label);
            }
            Pick("Coop");
            session.Tick();
            Pick("Island guide");
            Pick("Guide pages");
            Pick("New page");
            Pick("Related");
            Pick("First note");
            Pick("Description");
            Pick("First note   Visible");
            Pick("Next");
            Pick("2 of 2");
            Pick("Back");
            Pick("Close guide");
            Ok(!session.Active && GameLoad.Instance.Writes == 0 && gm.Calls == 0 && session.Book == null,
                "read multiple pages locally without action calls, writes or network");
        }
        finally
        {
            session.Reset();
            ResetContent();
        }
    }
}
