// SPDX-License-Identifier: GPL-3.0-only
// Synthetic minimal fixture for managed binding tests, never included in the game folder.
public class MBSingleton<T>
{
    public static T Instance
    {
        get; set;
    }
}
public partial class GameManager : MBSingleton<GameManager>
{
    public bool IsInitializing, IsCatchingUp, EnvironmentTransition, LeavingEnvironment, PerformingObjectiveActions;
    public bool CardsLoaded = true;
    public static bool PerformingAction
    {
        get; set;
    }
    public GameStates CurrentGameState = GameStates.SELECT;
    public static GameStates CurrentState => Instance.CurrentGameState;
    public DayTimeSettings DaySettings = new();
    public static Actor CurrentPlayerCharacter = new() { UniqueID = "test_1", name = "Hunter" };
    public Actor CurrentEnvironment { get; set; } = new() { UniqueID = "test_location", name = "Beach" };
    public Actor PrevEnvironment;
    public int CurrentTravelIndex, CurrentMiniTicks;
    public int CurrentDay { get; set; } = 1;
    public int DayTimePoints { get; set; } = 8;
    public List<InGameStat> AllStats = new();
    public bool IsSafeMode;
    public static Gamemode CurrentGamemode;
}
public class Actor : UniqueIDScriptable
{
    public LocalizedString CharacterName;
    public bool CustomCharacter;
    public string PortraitID;
    public int CharacterScore;
    public List<CharacterPerk> CharacterPerks = new();
    public CardData Environment, Weather;
    public CardData[] Locations, BaseAndItemCards, StartingClothes;
    public bool IsUnlocked = true;
}
public enum GameStates
{
    SELECT, PLAYINGCARD, NIGHT
}
public struct DayTimeSettings
{
    public DayTimeSettings()
    {
    }
    public int DailyPoints = 96, MiniTicksPerTick = 4; public bool UseMiniTicks = true; public float PointToHours => 24f / DailyPoints; public float MiniTicksToHours => PointToHours / MiniTicksPerTick;
}
public class InGameStat
{
    public float NormalizedVisibleValue;
    public GameStat StatModel = new(); public float CurrentBaseValue { get; set; } = 60;
}
public class GameStat : UniqueIDScriptable
{
    public LocalizedString GameName;
    public bool VisibleInDetailedList;
    public LocalizedString Description;
    public RangeValues MinMaxValue = new(); public float BaseRatePerTick = 1;
}
public class RangeValues
{
    public float x = 0, y = 4880;
}
