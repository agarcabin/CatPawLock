using System;
using System.Collections.Generic;

namespace CatPawLock.Core
{
    public enum PawTriggerReason
    {
        None = 0,
        AdjacentSimultaneousCluster = 1,
        TotalSimultaneousKeys = 2,
        AdjacentBurstStomp = 3,
        HoldTimeout = 4
    }

    public sealed class PawDetectionResult
    {
        public bool Triggered { get; private set; }
        public PawTriggerReason Reason { get; private set; }
        public int ClusterSize { get; private set; }
        public int SimultaneousCount { get; private set; }
        public string Summary { get; private set; }

        public static readonly PawDetectionResult NotTriggered = new PawDetectionResult(
            false, PawTriggerReason.None, 0, 0, string.Empty);

        public PawDetectionResult(bool triggered, PawTriggerReason reason, int clusterSize, int simultaneousCount, string summary)
        {
            Triggered = triggered;
            Reason = reason;
            ClusterSize = clusterSize;
            SimultaneousCount = simultaneousCount;
            Summary = summary;
        }
    }

    public sealed class CatPawDetector
    {
        private sealed class ActiveKeyInfo
        {
            public long FirstDownMs;
            public long LastSeenMs;
        }

        private sealed class BurstPressEvent
        {
            public int VkCode;
            public long TimestampMs;
        }

        public const double AdjacentDistanceThreshold = 1.6;
        public const long DefaultStuckKeyTimeoutMs = 2500;

        private readonly Dictionary<int, ActiveKeyInfo> _activeNonModifierKeys = new Dictionary<int, ActiveKeyInfo>();
        private readonly HashSet<int> _activeCommandModifiers = new HashSet<int>();
        private readonly List<BurstPressEvent> _recentPresses = new List<BurstPressEvent>();
        private SensitivityProfile _profile;
        private long _stuckKeyTimeoutMs;

        public CatPawDetector(SensitivityLevel level)
        {
            _profile = SensitivityProfile.FromLevel(level);
            _stuckKeyTimeoutMs = DefaultStuckKeyTimeoutMs;
        }

        public SensitivityLevel Sensitivity
        {
            get { return _profile.Level; }
            set { _profile = SensitivityProfile.FromLevel(value); }
        }

        public long StuckKeyTimeoutMs
        {
            get { return _stuckKeyTimeoutMs; }
            set { _stuckKeyTimeoutMs = value > 200 ? value : 200; }
        }

        public int ActiveNonModifierCount
        {
            get { return _activeNonModifierKeys.Count; }
        }

        public void Reset()
        {
            _activeNonModifierKeys.Clear();
            _activeCommandModifiers.Clear();
            _recentPresses.Clear();
        }

        public PawDetectionResult OnKeyDown(int vkCode, long timestampMs)
        {
            PruneStaleKeys(timestampMs);

            if (KeyboardLayout.IsModifierKey(vkCode))
            {
                if (KeyboardLayout.IsCommandModifierKey(vkCode))
                {
                    _activeCommandModifiers.Add(vkCode);
                }
                return PawDetectionResult.NotTriggered;
            }

            bool isRepeat = false;
            ActiveKeyInfo existing;
            if (_activeNonModifierKeys.TryGetValue(vkCode, out existing))
            {
                existing.LastSeenMs = timestampMs;
                isRepeat = true;
            }
            else
            {
                ActiveKeyInfo info = new ActiveKeyInfo();
                info.FirstDownMs = timestampMs;
                info.LastSeenMs = timestampMs;
                _activeNonModifierKeys[vkCode] = info;
            }

            // Anti-false-positive: normal command shortcuts (Ctrl+C, Ctrl+Shift+P, Alt+Tab, Win+D)
            // involve a command modifier + a single primary key. Never trigger or pollute burst history.
            if (_activeCommandModifiers.Count > 0 && _activeNonModifierKeys.Count <= 1)
            {
                return PawDetectionResult.NotTriggered;
            }

            if (!isRepeat)
            {
                BurstPressEvent ev = new BurstPressEvent();
                ev.VkCode = vkCode;
                ev.TimestampMs = timestampMs;
                _recentPresses.Add(ev);
            }

            PruneBurstWindow(timestampMs);

            // 1. Check simultaneously held non-modifier keys
            List<int> activeKeys = new List<int>(_activeNonModifierKeys.Keys);
            int maxSimultaneousCluster = ComputeLargestAdjacentCluster(activeKeys);

            if (maxSimultaneousCluster >= _profile.AdjacentSimultaneousThreshold)
            {
                return new PawDetectionResult(
                    true,
                    PawTriggerReason.AdjacentSimultaneousCluster,
                    maxSimultaneousCluster,
                    activeKeys.Count,
                    string.Format("检测到 {0} 个相邻按键同时被压下", maxSimultaneousCluster));
            }

            if (activeKeys.Count >= _profile.AnySimultaneousThreshold)
            {
                if (!_profile.RequireCompactSpanForAnyThreshold || IsCompactSpan(activeKeys, _profile.MaxCompactSpanDiameter))
                {
                    return new PawDetectionResult(
                        true,
                        PawTriggerReason.TotalSimultaneousKeys,
                        maxSimultaneousCluster,
                        activeKeys.Count,
                        string.Format("检测到 {0} 个按键同时并发按下", activeKeys.Count));
                }
            }

            // 2. Check short high-density adjacent burst (only on fresh non-repeat keydowns)
            if (!isRepeat)
            {
                HashSet<int> uniqueBurstKeys = new HashSet<int>();
                for (int i = 0; i < _recentPresses.Count; i++)
                {
                    uniqueBurstKeys.Add(_recentPresses[i].VkCode);
                }

                if (uniqueBurstKeys.Count >= _profile.BurstAdjacentThreshold)
                {
                    List<int> burstList = new List<int>(uniqueBurstKeys);
                    int maxBurstCluster = ComputeLargestAdjacentCluster(burstList);
                    if (maxBurstCluster >= _profile.BurstAdjacentThreshold)
                    {
                        return new PawDetectionResult(
                            true,
                            PawTriggerReason.AdjacentBurstStomp,
                            maxBurstCluster,
                            activeKeys.Count,
                            string.Format("检测到 {0}ms 内 {1} 个相邻按键高频乱击", _profile.BurstWindowMs, maxBurstCluster));
                    }
                }
            }

            return PawDetectionResult.NotTriggered;
        }

        public void OnKeyUp(int vkCode, long timestampMs)
        {
            if (KeyboardLayout.IsCommandModifierKey(vkCode))
            {
                _activeCommandModifiers.Remove(vkCode);
                // Also normalize generic vs left/right modifier release
                if (vkCode == KeyboardLayout.VK_CONTROL)
                {
                    _activeCommandModifiers.Remove(KeyboardLayout.VK_LCONTROL);
                    _activeCommandModifiers.Remove(KeyboardLayout.VK_RCONTROL);
                }
                else if (vkCode == KeyboardLayout.VK_MENU)
                {
                    _activeCommandModifiers.Remove(KeyboardLayout.VK_LMENU);
                    _activeCommandModifiers.Remove(KeyboardLayout.VK_RMENU);
                }
                return;
            }

            if (KeyboardLayout.IsModifierKey(vkCode))
            {
                return;
            }

            _activeNonModifierKeys.Remove(vkCode);
            PruneStaleKeys(timestampMs);
        }

        private void PruneStaleKeys(long nowMs)
        {
            if (_activeNonModifierKeys.Count == 0)
            {
                return;
            }

            List<int> expired = null;
            foreach (KeyValuePair<int, ActiveKeyInfo> kv in _activeNonModifierKeys)
            {
                if (nowMs - kv.Value.LastSeenMs > _stuckKeyTimeoutMs)
                {
                    if (expired == null)
                    {
                        expired = new List<int>();
                    }
                    expired.Add(kv.Key);
                }
            }

            if (expired != null)
            {
                for (int i = 0; i < expired.Count; i++)
                {
                    _activeNonModifierKeys.Remove(expired[i]);
                }
            }
        }

        private void PruneBurstWindow(long nowMs)
        {
            long cutoff = nowMs - _profile.BurstWindowMs;
            int removeCount = 0;
            while (removeCount < _recentPresses.Count && _recentPresses[removeCount].TimestampMs < cutoff)
            {
                removeCount++;
            }
            if (removeCount > 0)
            {
                _recentPresses.RemoveRange(0, removeCount);
            }
        }

        public static int ComputeLargestAdjacentCluster(IList<int> keys)
        {
            int count = keys.Count;
            if (count <= 1)
            {
                return count;
            }

            bool[] visited = new bool[count];
            int best = 0;
            Queue<int> queue = new Queue<int>();

            for (int i = 0; i < count; i++)
            {
                if (visited[i])
                {
                    continue;
                }

                visited[i] = true;
                queue.Enqueue(i);
                int componentSize = 0;

                while (queue.Count > 0)
                {
                    int current = queue.Dequeue();
                    componentSize++;

                    for (int next = 0; next < count; next++)
                    {
                        if (!visited[next] && KeyboardLayout.ArePhysicallyAdjacent(keys[current], keys[next], AdjacentDistanceThreshold))
                        {
                            visited[next] = true;
                            queue.Enqueue(next);
                        }
                    }
                }

                if (componentSize > best)
                {
                    best = componentSize;
                }
            }

            return best;
        }

        public static bool IsCompactSpan(IList<int> keys, double maxDiameter)
        {
            List<KeyCoord> coords = new List<KeyCoord>();
            for (int i = 0; i < keys.Count; i++)
            {
                KeyCoord coord;
                if (KeyboardLayout.TryGetCoord(keys[i], out coord))
                {
                    coords.Add(coord);
                }
            }

            if (coords.Count < 2)
            {
                return false;
            }

            double maxDist = 0.0;
            for (int i = 0; i < coords.Count; i++)
            {
                for (int j = i + 1; j < coords.Count; j++)
                {
                    double d = KeyboardLayout.Distance(coords[i], coords[j]);
                    if (d > maxDist)
                    {
                        maxDist = d;
                    }
                }
            }

            return maxDist <= maxDiameter;
        }
    }
}
