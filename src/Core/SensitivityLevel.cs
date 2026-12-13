using System;

namespace CatPawLock.Core
{
    public enum SensitivityLevel
    {
        Gentle = 0,
        Standard = 1,
        Sensitive = 2
    }

    public sealed class SensitivityProfile
    {
        public SensitivityLevel Level { get; private set; }
        public string DisplayName { get; private set; }
        public string ShortRuleText { get; private set; }
        public int AdjacentSimultaneousThreshold { get; private set; }
        public int AnySimultaneousThreshold { get; private set; }
        public bool RequireCompactSpanForAnyThreshold { get; private set; }
        public double MaxCompactSpanDiameter { get; private set; }
        public int BurstWindowMs { get; private set; }
        public int BurstAdjacentThreshold { get; private set; }

        private SensitivityProfile(
            SensitivityLevel level,
            string displayName,
            string shortRuleText,
            int adjacentSimultaneousThreshold,
            int anySimultaneousThreshold,
            bool requireCompactSpanForAnyThreshold,
            double maxCompactSpanDiameter,
            int burstWindowMs,
            int burstAdjacentThreshold)
        {
            Level = level;
            DisplayName = displayName;
            ShortRuleText = shortRuleText;
            AdjacentSimultaneousThreshold = adjacentSimultaneousThreshold;
            AnySimultaneousThreshold = anySimultaneousThreshold;
            RequireCompactSpanForAnyThreshold = requireCompactSpanForAnyThreshold;
            MaxCompactSpanDiameter = maxCompactSpanDiameter;
            BurstWindowMs = burstWindowMs;
            BurstAdjacentThreshold = burstAdjacentThreshold;
        }

        public static SensitivityProfile FromLevel(SensitivityLevel level)
        {
            switch (level)
            {
                case SensitivityLevel.Gentle:
                    return new SensitivityProfile(
                        SensitivityLevel.Gentle,
                        "轻柔",
                        "相邻同时 ≥4 键 · 任意 ≥5 键 · 0.2s 内相邻乱击 ≥5 键时自动锁住（少误触）",
                        4,
                        5,
                        false,
                        0.0,
                        200,
                        5);

                case SensitivityLevel.Sensitive:
                    return new SensitivityProfile(
                        SensitivityLevel.Sensitive,
                        "灵敏",
                        "相邻同时 ≥3 键 · 紧凑 ≥3 键 · 0.32s 内相邻乱击 ≥3 键时立刻锁住",
                        3,
                        3,
                        true,
                        4.2,
                        320,
                        3);

                case SensitivityLevel.Standard:
                default:
                    return new SensitivityProfile(
                        SensitivityLevel.Standard,
                        "标准",
                        "相邻同时 ≥3 键 · 任意 ≥4 键 · 0.25s 内相邻乱击 ≥4 键时自动锁住",
                        3,
                        4,
                        false,
                        0.0,
                        250,
                        4);
            }
        }
    }
}
