public enum GameMode
{
    Round,
    TimeAttack,
    ReactionTime,
    Tracking,
    Memory,
    Defense
}

public static class GameSettings
{
    public static GameMode SelectedMode = GameMode.Round;
}