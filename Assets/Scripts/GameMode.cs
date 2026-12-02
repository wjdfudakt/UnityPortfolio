public enum GameMode
{
    Score = 0,
    TimeAttack = 1,
    ReactionTime = 2,
    Tracking = 3,
    Memory = 4,
    Defense = 5,
    Round = 6
}

public static class GameSettings
{
    public static GameMode SelectedMode = GameMode.Score;
}