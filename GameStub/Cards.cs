// SPDX-License-Identifier: GPL-3.0-only
// Minimal test doubles, not shipped as assemblies.
public enum RemoveOption
{
    Standard, TransferInventory, RemoveAll
}
public class Option
{
    public bool Active;
}
public class UniqueIDScriptable
{
    public string UniqueID, name;
    public static Dictionary<string, CardData> Registry = new();
    public static Dictionary<string, UniqueIDScriptable> AllUniqueObjects = new();
    public static T GetFromID<T>(string id) where T : UniqueIDScriptable => Registry.TryGetValue(id, out var value) ? value as T : null;
}
public class CardData : UniqueIDScriptable
{
    public CardData() { name = "Sticks"; }
    public string CardType = "Item";
    public LocalizedString CardName, CardDescription;
    public bool CannotBeTrashed, IsArmor, IsWeapon, HasPassiveEffects, HasRemoteEffects, IsAmmo, IsCover;
    public bool CanPile = true, IsTravellingCard, CanCook;
    public CardAction[] CardInteractions, DismantleActions, OnStatsChangeActions;
    public BlueprintStage[] BlueprintStages;
    public CardDrop[] BlueprintResult;
    public CardTag[] CardTags, EquipmentTags;
    public bool UniqueOnBoard, HasInventory, IsEquipment, CanContainLiquid, IsTravelCard, HasOnDestroyDrops;
    public Option SpoilageTime = new(), UsageDurability = new(), FuelCapacity = new(), Progress = new(), SpecialDurability1 = new(),
                  SpecialDurability2 = new(), SpecialDurability3 = new(), SpecialDurability4 = new();
}
public class SlotInfo
{
    public string SlotType = "Item";
}
public class InGameCardBase
{
    public CardData CardModel;
    public int CardCreationIndex;
    public bool Destroyed, InBackground, IsInventoryCard, IsPinned, MarkedAsBlueprintIngredient, IsPerformingAction, HasInventoryContent, IsBlueprintInstance;
    public object CurrentContainer, ContainedLiquid;
    public bool HasExternalPassiveEffects;
    public SlotInfo CurrentSlotInfo = new();
    public float BlueprintBuildPercentage;
    public string CustomName = "";
}
public class LocalizedString
{
    public string LocalizedText;
    public string LocalizationKey = "TimeSkipOptions_Actions[0].ActionName", DefaultText = "Rest";
}
public class CardAction
{
    public LocalizedString ActionName = new(), ActionDescription;
    public CardsDropCollection[] ProducedCards;
    public CardInteractionTrigger CompatibleCards;
    public int UnmodifiedDaytimeCost = 1, MiniTicksCost = 0, TotalDaytimeCost = 1, DaytimeCost = 1;
    public bool IsTravellingAction, DestroysReceivingCard;
    public bool Enabled = true;
    public bool QuickRequirementsCheck(object card, bool effect) => Enabled && effect;
    public bool EnoughDaylightPoints() => Enabled;
}
public class SpecialActionSet
{
    public CardAction[] Actions = { new() };
}
public partial class GameManager
{
    public List<InGameCardBase> AllCards = new();
    public InGameCardBase CurrentWeatherCard, CurrentEventCard;
    public SpecialActionSet TimeOptions = new();
    public int Calls, Index, CurrentActionCounter;
    public bool AnyActionBlockers;
    public CardAction CurrentOutOfBaseAction, RootAction;
    public bool Delay;
    public static void GiveCard(CardData data, bool complete)
    {
        Instance.Calls++;
        if (!Instance.Delay && complete)
            Instance.AllCards.Add(new()
            {
                CardModel = data,
                CardCreationIndex = ++Instance.Index,
                CurrentSlotInfo = new()
                {
                    SlotType = data.CardType
                }
            });
    }
    public System.Collections.IEnumerator RemoveCard(InGameCardBase card, bool now, bool drops, RemoveOption opt, bool noSpill)
    {
        Calls++;
        if (!Delay && now && !drops && opt == RemoveOption.Standard && noSpill)
            AllCards.Remove(card);
        yield break;
    }
    public object StartCoroutine(System.Collections.IEnumerator op)
    {
        while (op.MoveNext())
        {
        }
        return op;
    }
    public static object PerformAction(CardAction a, InGameCardBase target, bool fast)
    {
        if (fast || target != null || !a.Enabled)
            throw new Exception("Unexpected action");
        Instance.DayTimePoints += a.UnmodifiedDaytimeCost;
        return a;
    }
}
