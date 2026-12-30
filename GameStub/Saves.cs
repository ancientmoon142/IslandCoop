// SPDX-License-Identifier: GPL-3.0-only
public class CardSaveData
{
    public string CardID;
    public bool NotYetCreated;
    public SlotInfo SlotInformation;
}
public class GameSaveData
{
    public int CurrentDay, CurrentDayTimePoints, CurrentMiniTicks, CurrentTravelIndex;
    public string CurrentCharacter;
    public PlayerCharacterSaveData CharacterData;
    public CardSaveData CurrentEnvironmentCard;
    public List<CardSaveData> CurrentCardsData = new();
}
public class GameSaveFile
{
    public int SlotIndex;
    public string FileName;
    public GameSaveData MainData = new();
}
public class GameLoad
{
    public static GameLoad Instance = new();
    public int CurrentGameDataIndex { get; set; } = 0;
    public bool Fail, Stale, LostCards;
    public int Writes, Checkpoints;
    public List<GameSaveFile> Games = new() { new() { SlotIndex = 0, FileName = "first-test-slot" }, new() { SlotIndex = 1, FileName = "second-test-slot" } };
    public bool AutoSaveGame(bool checkpoint)
    {
        if (checkpoint)
            Checkpoints++;
        Writes++;
        if (Fail)
            return false;
        if (!Stale)
        {
            var gm = GameManager.Instance;
            Games.Single(s => s.SlotIndex == CurrentGameDataIndex).MainData = new GameSaveData
            {
                CurrentDay = gm.CurrentDay,
                CurrentDayTimePoints = gm.DayTimePoints,
                CurrentMiniTicks = gm.CurrentMiniTicks,
                CurrentTravelIndex = gm.CurrentTravelIndex,
                CurrentCharacter = GameManager.CurrentPlayerCharacter.UniqueID,
                CharacterData = PlayerCharacterSaveData.From(GameManager.CurrentPlayerCharacter),
                CurrentEnvironmentCard = new() { CardID = gm.CurrentEnvironment.UniqueID },
                CurrentCardsData = LostCards ? new List<CardSaveData>() : gm.AllCards
                    .Where(c => !c.Destroyed && !c.InBackground && !c.IsInventoryCard && c.CurrentContainer == null && c.CardModel != null)
                    .Select(c => new CardSaveData { CardID = c.CardModel.UniqueID, SlotInformation = c.CurrentSlotInfo }).ToList()
            };
        }
        return true;
    }
}
