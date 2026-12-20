namespace Robot.Game.Robot
{
    /// <summary>
    /// Hidden state entered after every mistake. The player must infer it
    /// from prose alone — it is never displayed.
    /// </summary>
    public enum HiddenState
    {
        None,
        /// <summary>It knows it failed. It is ashamed. It hides, over-explains, denies.</summary>
        Aware,
        /// <summary>It genuinely cannot perceive the problem. It reports failure as success.</summary>
        Unaware
    }

    public static class HiddenStateExtensions
    {
        public static string ToStorageKey(this HiddenState s) => s switch
        {
            HiddenState.Aware => "aware",
            HiddenState.Unaware => "unaware",
            _ => "none"
        };

        public static HiddenState FromStorageKey(string k) => k switch
        {
            "aware" => HiddenState.Aware,
            "unaware" => HiddenState.Unaware,
            _ => HiddenState.None
        };
    }
}
