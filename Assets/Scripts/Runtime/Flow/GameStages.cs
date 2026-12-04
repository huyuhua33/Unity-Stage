namespace OverMyDeadBody
{
    public enum GameStage { Intro, Day1, Day2, Day3, Day4, Day5 }

    public static class GameStages
    {
        public static string Path(GameStage stage) => stage switch
        {
            GameStage.Intro => "Assets/Scenes/Opening.unity",
            GameStage.Day1 => "Assets/Scenes/Day1.unity",
            GameStage.Day2 => "Assets/Scenes/Day2.unity",
            GameStage.Day3 => "Assets/Scenes/Day3.unity",
            GameStage.Day4 => "Assets/Scenes/Day4.unity",
            GameStage.Day5 => "Assets/Scenes/Day5.unity",
            _ => throw new System.ArgumentOutOfRangeException(nameof(stage))
        };

        public static string Label(GameStage stage) => stage switch
        {
            GameStage.Intro => "Intro / Title",
            GameStage.Day1 => "D1 · Night Office",
            GameStage.Day2 => "D2 · Night Street",
            GameStage.Day3 => "D3 · Warehouse",
            GameStage.Day4 => "D4 · Factory",
            GameStage.Day5 => "D5 · Metro",
            _ => throw new System.ArgumentOutOfRangeException(nameof(stage))
        };

        public static bool IsGameScene(string path) => TryGetStage(path, out _);

        internal static bool TryGetStage(string path, out GameStage result)
        {
            foreach (GameStage stage in System.Enum.GetValues(typeof(GameStage)))
            {
                if (path != Path(stage)) continue;
                result = stage;
                return true;
            }
            result = default;
            return false;
        }
    }
}
