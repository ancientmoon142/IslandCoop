// SPDX-License-Identifier: GPL-3.0-only
// Synthetic game objects for exercising the handbook. No serialized content.
public class GuideManager : MBSingleton<GuideManager>
{
    public static List<ContentPage> GuidePages = new();
    public List<GuideRecord> AllEntries = new();
}
public class GuideRecord
{
    public string name;
    public LocalizedString OverrideTitle, OverrideDescription;
    public List<GuideRecord> RelatedEntries = new();
    public List<CardData> AssociatedCards = new();
    public List<GameStat> AssociatedStats = new();
    public ContentPage ExplicitPage;
    public LocalizedString GetLocalizedTitle => OverrideTitle ?? AssociatedCards.FirstOrDefault()?.CardName ??
        AssociatedStats.FirstOrDefault()?.GameName;
    public LocalizedString GetLocalizedDescription => OverrideDescription ?? AssociatedCards.FirstOrDefault()?.CardDescription;
}
public class PlayerCharacter : Actor { }
public class GameModifierPackage : UniqueIDScriptable { public LocalizedString PackageName; }
public class PerkGroup : UniqueIDScriptable { public LocalizedString GroupName; }
public class PerkTabGroup : UniqueIDScriptable { public LocalizedString TabName; }
public class BookmarkGroup : UniqueIDScriptable { public LocalizedString GroupName; public CardData[] IncludedCards; }
public class EndgameLogCategory : UniqueIDScriptable { }
public class LocalTickCounter : UniqueIDScriptable { }
public class CharacterPerk : UniqueIDScriptable
{
    public LocalizedString PerkName, PerkDescription, PerkUnlockConditions;
    public int DifficultyRating;
    public CardData[] AddedCards, EquippedCards;
    public bool StartUnlocked, Complete;
}
public class Gamemode : UniqueIDScriptable
{
    public LocalizedString ModeName;
    public Actor[] PlayableCharacters, PremadeCustomCharacters;
}
public class PlayerCharacterSaveData
{
    public string CharacterName, PortraitID;
    public List<string> CharacterPerks;
    public bool IsValid = true;
    public static PlayerCharacterSaveData From(Actor player) => player.CustomCharacter ? new()
    {
        CharacterName = player.CharacterName?.DefaultText,
        PortraitID = player.PortraitID,
        CharacterPerks = player.CharacterPerks.Select(p => p.UniqueID).ToList()
    } : null;
}
public class CardDrop
{
    public CardData DroppedCard;
    public DropAmount Quantity;
}
public class CardTag
{
    public string name;
    public LocalizedString InGameName;
}
public class CardTabGroup
{
    public string name;
    public LocalizedString TabName;
    public CardData[] IncludedCards;
}
public class BlueprintStage
{
    public BlueprintElement[] RequiredElements;
}
public class BlueprintElement
{
    public CardData RequiredCard;
    public CardTabGroup RequiredTabGroup;
    public int RequiredQuantity;
    public bool DontSpend;
    public LiquidContentCondition RequiredLiquidContent;
}
public class Objective : UniqueIDScriptable
{
    public LocalizedString ObjectiveDescription;
    public CardAction[] OnCompleteActions;
    public bool JournalObjective, Complete;
    public float CompletionPercent;
}
public class Encounter : UniqueIDScriptable
{
    public LocalizedString EncounterTitle, EnemyName;
    public CardAction[] PlayerActions;
}
public partial class GameManager
{
    public List<CardData> BlueprintModelCards = new(), EncounteredEvents = new(), UnlockedImprovements = new();
    public List<CharacterPerk> AllPerks = new();
    public List<Objective> AllObjectives = new(), HiddenObjectives = new();
    public List<InGameCardBase> LocationCards = new();
    public InGameCardBase CurrentExplorableCard;
    public List<CardData> AllBlueprintModels = new(), PurchasableBlueprintCards = new();
    public ContentDisplayer Guide, Journal, DefaultJournal, DefaultGuide;
    public List<SelfTriggeredAction> AllSelfActions = new();
}
public class EncounterPopup : MBSingleton<EncounterPopup>
{
    public bool OngoingEncounter;
    public InGameEncounter CurrentEncounter;
}
public class InGameEncounter
{
    public Encounter EncounterModel;
}
public struct DropAmount
{
    public int x, y;
}
public class ContentDisplayer
{
    public List<ContentPage> AllPages = new();
}
public class ContentPage
{
    public string name;
    public LocalizedString PageTitle;
    public ContentSection[] Sections;
}
public class ContentSection
{
    public PieceOfInfo[] Entries;
}
public class PieceOfInfo
{
    public LocalizedString Title, Content;
    public bool CanShow;
    public Objective RelatedObjective;
}
public class SelfTriggeredAction : UniqueIDScriptable
{
    public CardAction[] Actions;
}
public class LiquidContentCondition
{
    public bool IsActive, IsEmpty;
    public RangeValues RequiredQuantity;
    public CardData RequiredLiquid;
    public CardTabGroup RequiredGroup;
}
public class LiquidDrop
{
    public CardData LiquidCard;
}
public class CardsDropCollection
{
    public LiquidDrop CreatedLiquid;
    public CardDrop[] DroppedCards;
    public Encounter DroppedEncounter;
}
public struct CardInteractionTrigger
{
    public CardData[] TriggerCards;
    public CardTag[] TriggerTags;
}
