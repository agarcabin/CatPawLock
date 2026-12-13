using System;
using System.Collections.Generic;

namespace CatPawLock.Core
{
    /// <summary>
    /// Detects a single non-modifier key that has been continuously held down
    /// for longer than a configured threshold (the "cat is sleeping on one key" case).
    /// Only non-modifier keys are tracked; modifiers (Ctrl/Alt/Shift/Win) are ignored.
    /// </summary>
    public sealed class HoldKeyDetector
    {
        private readonly Dictionary<int, long> _downSinceMs = new Dictionary<int, long>();
        private long _thresholdMs;

        public HoldKeyDetector(long thresholdMs)
        {
            ThresholdMs = thresholdMs;
        }

        public long ThresholdMs
        {
            get { return _thresholdMs; }
            set { _thresholdMs = value > 0 ? value : 4000; }
        }

        public int HeldKeyCount
        {
            get { return _downSinceMs.Count; }
        }

        public void Reset()
        {
            _downSinceMs.Clear();
        }

        public void OnKeyDown(int vkCode, long nowMs)
        {
            if (KeyboardLayout.IsModifierKey(vkCode))
            {
                return;
            }

            if (!_downSinceMs.ContainsKey(vkCode))
            {
                _downSinceMs[vkCode] = nowMs;
            }
        }

        public void OnKeyUp(int vkCode, long nowMs)
        {
            _downSinceMs.Remove(vkCode);
        }

        /// <summary>
        /// Returns true if any tracked key has been held for at least <see cref="ThresholdMs"/>.
        /// </summary>
        public bool CheckHold(long nowMs, out int heldVkCode)
        {
            heldVkCode = 0;
            foreach (KeyValuePair<int, long> kv in _downSinceMs)
            {
                if (nowMs - kv.Value >= _thresholdMs)
                {
                    heldVkCode = kv.Key;
                    return true;
                }
            }
            return false;
        }
    }
}
