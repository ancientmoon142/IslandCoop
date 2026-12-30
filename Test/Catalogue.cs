// SPDX-License-Identifier: GPL-3.0-only
using Island;

// Optional test only. A local APK supplies metadata through stdin. Never save
// or print titles, text, game object IDs, or the generated catalogue.
public static partial class Tests
{
    sealed class Requirement
    {
        public string Card { get; set; }
        public string Group { get; set; }
        public int Quantity { get; set; }
        public bool Keep { get; set; }
        public bool Active { get; set; }
        public string Liquid { get; set; }
        public string LiquidGroup { get; set; }
        public float[] Range { get; set; }
    }

    sealed class Output
    {
        public string Card { get; set; }
        public int[] Quantity { get; set; }
    }

    sealed class Reward
    {
        public string Encounter { get; set; }
        public string Liquid { get; set; }
        public Output[] Items { get; set; }
    }

    sealed class Effect
    {
        public string Group { get; set; }
        public LocalizedString ActionName { get; set; }
        public LocalizedString ActionDescription { get; set; }
        public int DaytimeCost { get; set; }
        public Reward[] Drops { get; set; }
        public string[] Cards { get; set; }
        public string[] Tags { get; set; }
    }

    sealed class Note
    {
        public LocalizedString Title { get; set; }
        public LocalizedString Content { get; set; }
        public string Goal { get; set; }
    }

    sealed class Definition
    {
        public string Key { get; set; }
        public string Id { get; set; }
        public string Kind { get; set; }
        public string Name { get; set; }
        public LocalizedString Title { get; set; }
        public LocalizedString Description { get; set; }
        public string Category { get; set; }
        public bool UniqueOnBoard { get; set; }
        public bool Stateful { get; set; }
        public Requirement[][] Stages { get; set; }
        public Output[] Results { get; set; }
        public Effect[] Actions { get; set; }
        public Note[][] Sections { get; set; }
        public string[] CardTags { get; set; }
        public string[] EquipmentTags { get; set; }
        public int Rating { get; set; }
        public bool Unlocked { get; set; }
        public string Environment { get; set; }
        public string Weather { get; set; }
        public string ExplicitPage { get; set; }
        public string[] StartingClothes { get; set; }
        public string[] BaseAndItemCards { get; set; }
        public string[] Locations { get; set; }
        public string[] AddedCards { get; set; }
        public string[] EquippedCards { get; set; }
        public string[] CharacterPerks { get; set; }
        public string[] AssociatedCards { get; set; }
        public string[] AssociatedStats { get; set; }
        public string[] RelatedEntries { get; set; }
        public string[] PlayableCharacters { get; set; }
        public string[] IncludedCards { get; set; }

        public object Model()
        {
            object model = Kind switch
            {
                "CardData" => new CardData { CardName = Title, CardDescription = Description, CardType = Category, UniqueOnBoard = UniqueOnBoard,
                    UsageDurability = new Option { Active = Stateful } },
                "CharacterPerk" => new CharacterPerk { PerkName = Title, PerkDescription = Description, DifficultyRating = Rating, StartUnlocked = Unlocked },
                "Objective" => new Objective { ObjectiveDescription = Title },
                "GameStat" => new GameStat { GameName = Title, Description = Description },
                "Encounter" => new Encounter { EncounterTitle = Title },
                "PlayerCharacter" => new PlayerCharacter { CharacterName = Title },
                "Gamemode" => new Gamemode { ModeName = Title },
                "SelfTriggeredAction" => new SelfTriggeredAction(),
                "CardTag" or "EquipmentTag" => new CardTag { name = Name, InGameName = Title },
                "PerkGroup" => new PerkGroup { GroupName = Title },
                "PerkTabGroup" => new PerkTabGroup { TabName = Title },
                "GameModifierPackage" => new GameModifierPackage { PackageName = Title },
                "BookmarkGroup" => new BookmarkGroup { GroupName = Title },
                "EndgameLogCategory" => new EndgameLogCategory(),
                "LocalTickCounter" => new LocalTickCounter(),
                "GuideEntry" => new GuideRecord { name = Name, OverrideTitle = Title, OverrideDescription = Description },
                "ContentPage" => new ContentPage { name = Name, PageTitle = Title },
                "CardTabGroup" => new CardTabGroup { name = Name, TabName = Title },
                _ => throw new InvalidDataException("Unsupported test model")
            };
            if (model is UniqueIDScriptable entry)
            {
                entry.UniqueID = Id;
                entry.name = Name;
                UniqueIDScriptable.AllUniqueObjects.Add(Id, entry);
            }
            return model;
        }

        public void Connect(Dictionary<string, object> all)
        {
            T Find<T>(string key) where T : class => key == null ? null :
                all.TryGetValue(key, out var value) && value is T result ? result : throw new InvalidDataException("Invalid reference to " + typeof(T).Name);
            T[] List<T>(string[] keys) where T : class => (keys ?? Array.Empty<string>()).Select(Find<T>).ToArray();
            CardDrop Drop(Output d) => new()
            {
                DroppedCard = Find<CardData>(d.Card),
                Quantity = new DropAmount { x = d.Quantity[0], y = d.Quantity[1] }
            };
            CardAction[] Group(string key) => Actions.Where(x => x.Group == key).Select(effect => new CardAction
            {
                ActionName = effect.ActionName,
                ActionDescription = effect.ActionDescription,
                DaytimeCost = effect.DaytimeCost,
                CompatibleCards = new CardInteractionTrigger
                {
                    TriggerCards = List<CardData>(effect.Cards),
                    TriggerTags = List<CardTag>(effect.Tags)
                },
                ProducedCards = effect.Drops.Select(d => new CardsDropCollection
                {
                    DroppedCards = d.Items.Select(Drop).ToArray(),
                    CreatedLiquid = new LiquidDrop { LiquidCard = Find<CardData>(d.Liquid) },
                    DroppedEncounter = Find<Encounter>(d.Encounter)
                }).ToArray()
            }).ToArray();
            switch (all[Key])
            {
                case CardData card:
                    card.BlueprintStages = Stages.Select(s => new BlueprintStage
                    {
                        RequiredElements = s.Select(i => new BlueprintElement
                        {
                            RequiredCard = Find<CardData>(i.Card),
                            RequiredTabGroup = Find<CardTabGroup>(i.Group),
                            RequiredQuantity = i.Quantity, DontSpend = i.Keep,
                            RequiredLiquidContent = new LiquidContentCondition
                            {
                                IsActive = i.Active, RequiredLiquid = Find<CardData>(i.Liquid),
                                RequiredGroup = Find<CardTabGroup>(i.LiquidGroup),
                                RequiredQuantity = new RangeValues { x = i.Range[0], y = i.Range[1] }
                            }
                        }).ToArray()
                    }).ToArray();
                    card.BlueprintResult = Results.Select(Drop).ToArray();
                    card.CardTags = List<CardTag>(CardTags);
                    card.EquipmentTags = List<CardTag>(EquipmentTags);
                    card.CardInteractions = Group("CardInteractions");
                    card.DismantleActions = Group("DismantleActions");
                    card.OnStatsChangeActions = Group("OnStatsChangeActions");
                    break;
                case Objective goal:
                    goal.OnCompleteActions = Group("OnCompleteActions");
                    break;
                case Encounter encounter:
                    encounter.PlayerActions = Group("PlayerActions");
                    break;
                case CharacterPerk perk:
                    perk.AddedCards = List<CardData>(AddedCards);
                    perk.EquippedCards = List<CardData>(EquippedCards);
                    GameManager.Instance.AllPerks.Add(perk);
                    break;
                case Actor actor:
                    actor.CharacterPerks = List<CharacterPerk>(CharacterPerks).ToList();
                    actor.Environment = Find<CardData>(Environment);
                    actor.Weather = Find<CardData>(Weather);
                    actor.Locations = List<CardData>(Locations);
                    actor.StartingClothes = List<CardData>(StartingClothes);
                    actor.BaseAndItemCards = List<CardData>(BaseAndItemCards);
                    break;
                case Gamemode mode:
                    mode.PlayableCharacters = List<Actor>(PlayableCharacters);
                    GameManager.CurrentGamemode = mode;
                    break;
                case GuideRecord article:
                    article.ExplicitPage = Find<ContentPage>(ExplicitPage);
                    article.AssociatedCards = List<CardData>(AssociatedCards).ToList();
                    article.AssociatedStats = List<GameStat>(AssociatedStats).ToList();
                    article.RelatedEntries = List<GuideRecord>(RelatedEntries).ToList();
                    GuideManager.Instance.AllEntries.Add(article);
                    break;
                case ContentPage page:
                    page.Sections = Sections.Select(section => new ContentSection
                    {
                        Entries = section.Select(n => new PieceOfInfo
                        {
                            Title = n.Title, Content = n.Content, RelatedObjective = Find<Objective>(n.Goal)
                        }).ToArray()
                    }).ToArray();
                    GuideManager.GuidePages.Add(page);
                    break;
                case CardTabGroup group:
                    group.IncludedCards = List<CardData>(IncludedCards);
                    break;
                case BookmarkGroup bookmark:
                    bookmark.IncludedCards = List<CardData>(IncludedCards);
                    break;
                case SelfTriggeredAction action:
                    action.Actions = Group("Actions");
                    GameManager.Instance.AllSelfActions.Add(action);
                    break;
            }
        }
    }
}
