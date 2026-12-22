using System;
using System.Collections.Generic;

namespace CatPawLock.Core
{
    /// <summary>
    /// Outcome of feeding a key event through the detection engine.
    /// Carries a sanitised summary for logging; it never exposes the triggering
    /// key identity as text (only its virtual-key code for swallow bookkeeping).
    /// </summary>
    public sealed class DetectionDecision
    {
        public bool Triggered { get; private set; }
        public PawTriggerReason Reason { get; private set; }
        public string Summary { get; private set; }
        public int TriggerVk { get; private set; }

        public static readonly DetectionDecision NotTriggered = new DetectionDecision(
            false, PawTriggerReason.None, string.Empty, 0);

        public DetectionDecision(bool triggered, PawTriggerReason reason, string summary, int triggerVk)
        {
            Triggered = triggered;
            Reason = reason;
            Summary = summary ?? string.Empty;
            TriggerVk = triggerVk;
        }
    }

    /// <summary>
    /// Core detection coordinator shared by the concurrent "cat paw" detector and the
    /// new "hold key" detector. It owns the pause/auto-detect gating and latches after a
    /// trigger so a single paw event can never double-fire or double-count before Reset().
    /// This class is pure logic (no Win32/WPF), so it is fully unit-testable.
    /// </summary>
    public sealed class DetectionEngine
    {
        private readonly CatPawDetector _pawDetector;
        private readonly HoldKeyDetector _holdDetector;
        private readonly HashSet<int> _commandModifiers = new HashSet<int>();

        private AppSettings _settings;
        private bool _paused;
        private bool _latched;

        public DetectionEngine(AppSettings settings)
        {
            _settings = settings ?? new AppSettings();
            _pawDetector = new CatPawDetector(_settings.Sensitivity);
            _holdDetector = new HoldKeyDetector(_settings.GetHoldTimeoutSeconds() * 1000L);
        }

        public bool Paused
        {
            get { return _paused; }
            set
            {
                if (_paused != value)
                {
                    _paused = value;
                    if (_paused)
                    {
                        Reset();
                    }
                }
            }
        }

        public void ApplySettings(AppSettings settings)
        {
            if (settings == null)
            {
                return;
            }
            _settings = settings;
            _pawDetector.Sensitivity = settings.Sensitivity;
            _holdDetector.ThresholdMs = settings.GetHoldTimeoutSeconds() * 1000L;
            Reset();
        }

        public void Reset()
        {
            _pawDetector.Reset();
            _holdDetector.Reset();
            _commandModifiers.Clear();
            _latched = false;
        }

        public DetectionDecision OnKeyDown(int vkCode, long nowMs)
        {
            if (!_settings.AutoDetectEnabled || _paused || _latched)
            {
                return DetectionDecision.NotTriggered;
            }

            if (KeyboardLayout.IsCommandModifierKey(vkCode))
            {
                _commandModifiers.Add(vkCode);
            }

            PawDetectionResult paw = _pawDetector.OnKeyDown(vkCode, nowMs);
            if (paw.Triggered)
            {
                _latched = true;
                return new DetectionDecision(true, paw.Reason, paw.Summary, vkCode);
            }

            _holdDetector.OnKeyDown(vkCode, nowMs);
            return CheckHold(nowMs);
        }

        public DetectionDecision CheckHold(long nowMs)
        {
            int heldVk;
            if (!_settings.AutoDetectEnabled || _paused || _latched || _commandModifiers.Count != 0
                || !_holdDetector.CheckHold(nowMs, out heldVk))
                return DetectionDecision.NotTriggered;

            _latched = true;
            string summary = string.Format("检测到按键持续按住约 {0} 秒", _holdDetector.ThresholdMs / 1000);
            return new DetectionDecision(true, PawTriggerReason.HoldTimeout, summary, heldVk);
        }

        public void OnKeyUp(int vkCode, long nowMs)
        {
            if (KeyboardLayout.IsCommandModifierKey(vkCode))
            {
                _commandModifiers.Remove(vkCode);
            }
            _pawDetector.OnKeyUp(vkCode, nowMs);
            _holdDetector.OnKeyUp(vkCode, nowMs);
        }
    }
}
