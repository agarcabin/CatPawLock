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
        public int HoldTimeoutSeconds { get; private set; }

        private SensitivityProfile(
            SensitivityLevel level,
            string displayName,
            string shortRuleText,
            int adjacentSimultaneousThreshold,
            int anySimultaneousThreshold,
            bool requireCompactSpanForAnyThreshold,
            double maxCompactSpanDiameter,
            int burstWindowMs,
            int burstAdjacentThreshold,
            int holdTimeoutSeconds)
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
            HoldTimeoutSeconds = holdTimeoutSeconds;
        }

        public static SensitivityProfile FromLevel(SensitivityLevel level)
        {
            switch (level)
            {
                case SensitivityLevel.Gentle:
                    return new SensitivityProfile(
                        SensitivityLevel.Gentle,
                        "轻柔",
                        "相邻≥4键 · 任意≥5键 · 0.2s内乱击≥5键时锁住",
                        4,
                        5,
                        false,
                        0.0,
                        200,
                        5,
                        6);

                case SensitivityLevel.Sensitive:
                    return new SensitivityProfile(
                        SensitivityLevel.Sensitive,
                        "灵敏",
                        "相邻≥3键 · 紧凑≥3键 · 0.32s内乱击≥3键时锁住",
                        3,
                        3,
                        true,
                        4.2,
                        320,
                        3,
                        2);

                case SensitivityLevel.Standard:
                default:
                    return new SensitivityProfile(
                        SensitivityLevel.Standard,
                        "标准",
                        "相邻≥3键 · 任意≥4键 · 0.25s内乱击≥4键时锁住",
                        3,
                        4,
                        false,
                        0.0,
                        250,
                        4,
                        4);
            }
        }
    }
}
