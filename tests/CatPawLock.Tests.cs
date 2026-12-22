using System;
using System.Collections.Generic;
using System.IO;
using CatPawLock.Core;

namespace CatPawLock.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        public static int Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            RunTest("KeyboardLayout_AdjacentAndFarDistances", TestKeyboardLayoutDistances);
            RunTest("Detector_Standard_Adjacent3Triggers", TestStandardAdjacent3Triggers);
            RunTest("Detector_Standard_NonAdjacent3DoesNotTrigger", TestStandardNonAdjacent3DoesNotTrigger);
            RunTest("Detector_Standard_Any4SimultaneousTriggers", TestStandardAny4SimultaneousTriggers);
            RunTest("Detector_Standard_AdjacentBurstTriggers", TestStandardAdjacentBurstTriggers);
            RunTest("Detector_Standard_SlowSequentialDoesNotTrigger", TestStandardSlowSequentialDoesNotTrigger);
            RunTest("Detector_Standard_KeyAutoRepeatIgnored", TestStandardKeyAutoRepeatIgnored);
            RunTest("Detector_Standard_StuckKeyTimeoutCleanup", TestStandardStuckKeyTimeoutCleanup);
            RunTest("Detector_Standard_SpacebarClusterTriggers", TestStandardSpacebarClusterTriggers);
            RunTest("Detector_Gentle_Thresholds", TestGentleThresholds);
            RunTest("Detector_Sensitive_CompactSpanVsSpreadOut", TestSensitiveCompactVsSpread);
            RunTest("Detector_Sensitive_Burst320msTriggers", TestSensitiveBurstTriggers);
            RunTest("Detector_AntiFalsePositive_CommandShortcutsNeverTrigger", TestCommandShortcutsNeverTrigger);
            RunTest("Detector_AntiFalsePositive_FastTyping120WpmNeverTriggers", TestFastTyping120WpmNeverTriggers);
            RunTest("Passphrase_ExactAndCaseInsensitive", TestPassphraseExactAndCaseInsensitive);
            RunTest("Passphrase_SlidingWindowAndRepeatedPrefix", TestPassphraseSlidingWindow);
            RunTest("Passphrase_ValidationAndIdleReset", TestPassphraseValidationAndIdleReset);
            RunTest("HotkeySpec_ParseFormatAndMatch", TestHotkeySpecParseFormatAndMatch);
            RunTest("AppSettings_JsonRoundtripAndFaultTolerance", TestAppSettingsRoundtripAndFaultTolerance);
            RunTest("AppSettings_DailyCounterRolloverAndDiskPersistence", TestAppSettingsDailyRolloverAndPersistence);
            RunTest("AppSettings_NewFieldsRoundtripAndCompat", TestAppSettingsNewFieldsRoundtripAndCompat);
            RunTest("Detection_HoldTimeoutThresholdBoundary", TestHoldTimeoutThresholdBoundary);
            RunTest("Detection_HoldTimeoutMultiKeyAndLatch", TestHoldTimeoutMultiKeyAndLatch);
            RunTest("Detection_HoldTimeoutPausedState", TestHoldTimeoutPausedState);
            RunTest("LogService_WriteRolloverAndPrivacy", TestLogServiceWriteRolloverAndPrivacy);
            RunTest("PhotoService_DefaultOffAndFailureDegrade", TestPhotoServiceDefaultOffAndFailureDegrade);

            Console.WriteLine();
            Console.WriteLine(string.Format("Total: {0} passed, {1} failed", _passed, _failed));
            return _failed == 0 ? 0 : 1;
        }

        private static void RunTest(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine(string.Format("[PASS] {0}", name));
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine(string.Format("[FAIL] {0}: {1}", name, ex.Message));
            }
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        private static void AssertFalse(bool condition, string message)
        {
            if (condition) throw new Exception(message);
        }

        private static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception(string.Format("{0} (expected={1}, actual={2})", message, expected, actual));
            }
        }

        /// <summary>
        /// Returns a writable temp directory base. Prefers the TEMP environment variable over
        /// Path.GetTempPath() because GetTempPath() favors TMP, and some sandboxes only redirect
        /// TEMP (leaving TMP pointing at a non-writable location).
        /// </summary>
        private static string TestTempRoot()
        {
            string root = Environment.GetEnvironmentVariable("CATPAW_TEST_TEMP");
            if (!string.IsNullOrWhiteSpace(root)) return root;
            string temp = Environment.GetEnvironmentVariable("TEMP");
            if (string.IsNullOrWhiteSpace(temp))
            {
                temp = Environment.GetEnvironmentVariable("TMP");
            }
            if (string.IsNullOrWhiteSpace(temp))
            {
                temp = Path.GetTempPath();
            }
            return temp;
        }

        private static void TestKeyboardLayoutDistances()
        {
            AssertTrue(KeyboardLayout.ArePhysicallyAdjacent('A', 'S', CatPawDetector.AdjacentDistanceThreshold), "A and S should be adjacent");
            AssertTrue(KeyboardLayout.ArePhysicallyAdjacent('D', 'E', CatPawDetector.AdjacentDistanceThreshold), "D and E should be adjacent");
            AssertTrue(KeyboardLayout.ArePhysicallyAdjacent('D', 'C', CatPawDetector.AdjacentDistanceThreshold), "D and C should be adjacent");
            AssertTrue(KeyboardLayout.ArePhysicallyAdjacent('V', KeyboardLayout.VK_SPACE, CatPawDetector.AdjacentDistanceThreshold), "V and Space should be adjacent");
            AssertFalse(KeyboardLayout.ArePhysicallyAdjacent('A', 'D', CatPawDetector.AdjacentDistanceThreshold), "A and D should not be adjacent");
            AssertFalse(KeyboardLayout.ArePhysicallyAdjacent('Q', 'P', CatPawDetector.AdjacentDistanceThreshold), "Q and P should not be adjacent");
        }

        private static void TestStandardAdjacent3Triggers()
        {
            CatPawDetector det = new CatPawDetector(SensitivityLevel.Standard);
            AssertFalse(det.OnKeyDown('A', 100).Triggered, "1 key should not trigger");
            AssertFalse(det.OnKeyDown('S', 110).Triggered, "2 keys should not trigger");
            PawDetectionResult res = det.OnKeyDown('D', 120);
            AssertTrue(res.Triggered, "3 adjacent simultaneous keys should trigger Standard");
            AssertEqual(PawTriggerReason.AdjacentSimultaneousCluster, res.Reason, "Expected adjacent cluster reason");
            AssertEqual(3, res.ClusterSize, "Expected cluster size 3");
        }

        private static void TestStandardNonAdjacent3DoesNotTrigger()
        {
            CatPawDetector det = new CatPawDetector(SensitivityLevel.Standard);
            AssertFalse(det.OnKeyDown('Q', 100).Triggered, "Q down");
            AssertFalse(det.OnKeyDown('G', 110).Triggered, "G down");
            AssertFalse(det.OnKeyDown('P', 120).Triggered, "3 far keys should not trigger Standard");
        }

        private static void TestStandardAny4SimultaneousTriggers()
        {
            CatPawDetector det = new CatPawDetector(SensitivityLevel.Standard);
            AssertFalse(det.OnKeyDown('Q', 100).Triggered, "1");
            AssertFalse(det.OnKeyDown('T', 110).Triggered, "2");
            AssertFalse(det.OnKeyDown('P', 120).Triggered, "3");
            PawDetectionResult res = det.OnKeyDown('M', 130);
            AssertTrue(res.Triggered, "4 simultaneous non-modifier keys should trigger Standard");
            AssertEqual(PawTriggerReason.TotalSimultaneousKeys, res.Reason, "Expected total simultaneous reason");
        }

        private static void TestStandardAdjacentBurstTriggers()
        {
            CatPawDetector det = new CatPawDetector(SensitivityLevel.Standard);
            AssertFalse(det.OnKeyDown('A', 1000).Triggered, "A");
            det.OnKeyUp('A', 1020);
            AssertFalse(det.OnKeyDown('S', 1050).Triggered, "S");
            det.OnKeyUp('S', 1070);
            AssertFalse(det.OnKeyDown('D', 1100).Triggered, "D");
            det.OnKeyUp('D', 1120);
            PawDetectionResult res = det.OnKeyDown('F', 1180);
            AssertTrue(res.Triggered, "4 adjacent keys within 250ms should trigger burst");
            AssertEqual(PawTriggerReason.AdjacentBurstStomp, res.Reason, "Expected burst stomp reason");
        }

        private static void TestStandardSlowSequentialDoesNotTrigger()
        {
            CatPawDetector det = new CatPawDetector(SensitivityLevel.Standard);
            int[] seq = new int[] { 'A', 'S', 'D', 'F', 'G' };
            long t = 1000;
            for (int i = 0; i < seq.Length; i++)
            {
                AssertFalse(det.OnKeyDown(seq[i], t).Triggered, "Slow typing should not trigger");
                det.OnKeyUp(seq[i], t + 40);
                t += 120;
            }
        }

        private static void TestStandardKeyAutoRepeatIgnored()
        {
            CatPawDetector det = new CatPawDetector(SensitivityLevel.Standard);
            AssertFalse(det.OnKeyDown('W', 100).Triggered, "W down");
            AssertFalse(det.OnKeyDown('D', 120).Triggered, "D down");
            for (int i = 0; i < 25; i++)
            {
                AssertFalse(det.OnKeyDown('W', 150 + i * 30).Triggered, "Auto-repeat W should not trigger");
                AssertFalse(det.OnKeyDown('D', 160 + i * 30).Triggered, "Auto-repeat D should not trigger");
            }
            AssertEqual(2, det.ActiveNonModifierCount, "Active key count should stay 2");
        }

        private static void TestStandardStuckKeyTimeoutCleanup()
        {
            CatPawDetector det = new CatPawDetector(SensitivityLevel.Standard);
            det.StuckKeyTimeoutMs = 1500;
            AssertFalse(det.OnKeyDown('A', 100).Triggered, "A");
            AssertFalse(det.OnKeyDown('S', 120).Triggered, "S");
            // Simulate missed key-ups and 2 seconds passing
            AssertFalse(det.OnKeyDown('D', 2200).Triggered, "Stale keys should be pruned before D");
            AssertEqual(1, det.ActiveNonModifierCount, "Only D should remain active");
        }

        private static void TestStandardSpacebarClusterTriggers()
        {
            CatPawDetector det = new CatPawDetector(SensitivityLevel.Standard);
            AssertFalse(det.OnKeyDown('C', 100).Triggered, "C");
            AssertFalse(det.OnKeyDown('V', 110).Triggered, "V");
            PawDetectionResult res = det.OnKeyDown(KeyboardLayout.VK_SPACE, 120);
            AssertTrue(res.Triggered, "C+V+Space should form an adjacent 3-key cluster");
        }

        private static void TestGentleThresholds()
        {
            CatPawDetector det = new CatPawDetector(SensitivityLevel.Gentle);
            AssertFalse(det.OnKeyDown('A', 100).Triggered, "A");
            AssertFalse(det.OnKeyDown('S', 110).Triggered, "S");
            AssertFalse(det.OnKeyDown('D', 120).Triggered, "3 adjacent keys should not trigger Gentle");
            PawDetectionResult res = det.OnKeyDown('F', 130);
            AssertTrue(res.Triggered, "4 adjacent keys should trigger Gentle");

            det.Reset();
            AssertFalse(det.OnKeyDown('A', 1000).Triggered, "burst 1");
            det.OnKeyUp('A', 1015);
            AssertFalse(det.OnKeyDown('S', 1030).Triggered, "burst 2");
            det.OnKeyUp('S', 1045);
            AssertFalse(det.OnKeyDown('D', 1060).Triggered, "burst 3");
            det.OnKeyUp('D', 1075);
            AssertFalse(det.OnKeyDown('F', 1090).Triggered, "4-key burst should not trigger Gentle");
            det.OnKeyUp('F', 1105);
            PawDetectionResult burst5 = det.OnKeyDown('G', 1140);
            AssertTrue(burst5.Triggered, "5-key adjacent burst within 200ms should trigger Gentle");
        }

        private static void TestSensitiveCompactVsSpread()
        {
            CatPawDetector det = new CatPawDetector(SensitivityLevel.Sensitive);
            // Spread out across keyboard: Q + G + P (span > 4.2)
            AssertFalse(det.OnKeyDown('Q', 100).Triggered, "Q");
            AssertFalse(det.OnKeyDown('G', 110).Triggered, "G");
            AssertFalse(det.OnKeyDown('P', 120).Triggered, "Spread-out 3 keys should not trigger Sensitive");

            det.Reset();
            // Compact non-adjacent paw area: Q(1,1.3), E(1,3.3), C(3,4.1) -> diameter ~3.4 <= 4.2
            AssertFalse(det.OnKeyDown('Q', 500).Triggered, "Q");
            AssertFalse(det.OnKeyDown('E', 510).Triggered, "E");
            PawDetectionResult res = det.OnKeyDown('C', 520);
            AssertTrue(res.Triggered, "Compact 3-key simultaneous paw press should trigger Sensitive");
        }

        private static void TestSensitiveBurstTriggers()
        {
            CatPawDetector det = new CatPawDetector(SensitivityLevel.Sensitive);
            AssertFalse(det.OnKeyDown('S', 1000).Triggered, "S");
            det.OnKeyUp('S', 1040);
            AssertFalse(det.OnKeyDown('D', 1120).Triggered, "D");
            det.OnKeyUp('D', 1160);
            PawDetectionResult res = det.OnKeyDown('F', 1240);
            AssertTrue(res.Triggered, "3 adjacent keys within 320ms should trigger Sensitive");
        }

        private static void TestCommandShortcutsNeverTrigger()
        {
            SensitivityLevel[] levels = new SensitivityLevel[]
            {
                SensitivityLevel.Gentle, SensitivityLevel.Standard, SensitivityLevel.Sensitive
            };

            for (int l = 0; l < levels.Length; l++)
            {
                CatPawDetector det = new CatPawDetector(levels[l]);

                // Rapid Ctrl+A, Ctrl+C, Ctrl+V, Ctrl+S within 150ms
                AssertFalse(det.OnKeyDown(KeyboardLayout.VK_LCONTROL, 100).Triggered, "Ctrl down");
                AssertFalse(det.OnKeyDown('A', 110).Triggered, "Ctrl+A");
                det.OnKeyUp('A', 130);
                AssertFalse(det.OnKeyDown('C', 150).Triggered, "Ctrl+C");
                det.OnKeyUp('C', 170);
                AssertFalse(det.OnKeyDown('V', 190).Triggered, "Ctrl+V");
                det.OnKeyUp('V', 210);
                AssertFalse(det.OnKeyDown('S', 230).Triggered, "Ctrl+S");
                det.OnKeyUp('S', 250);
                det.OnKeyUp(KeyboardLayout.VK_LCONTROL, 260);

                // Ctrl+Shift+P
                AssertFalse(det.OnKeyDown(KeyboardLayout.VK_LCONTROL, 300).Triggered, "Ctrl");
                AssertFalse(det.OnKeyDown(KeyboardLayout.VK_LSHIFT, 310).Triggered, "Shift");
                AssertFalse(det.OnKeyDown('P', 320).Triggered, "Ctrl+Shift+P");
                det.OnKeyUp('P', 340);
                det.OnKeyUp(KeyboardLayout.VK_LSHIFT, 350);
                det.OnKeyUp(KeyboardLayout.VK_LCONTROL, 360);

                // Alt+Tab & Win+D
                AssertFalse(det.OnKeyDown(KeyboardLayout.VK_LMENU, 400).Triggered, "Alt");
                AssertFalse(det.OnKeyDown(KeyboardLayout.VK_TAB, 410).Triggered, "Alt+Tab");
                det.OnKeyUp(KeyboardLayout.VK_TAB, 430);
                det.OnKeyUp(KeyboardLayout.VK_LMENU, 440);

                AssertFalse(det.OnKeyDown(KeyboardLayout.VK_LWIN, 500).Triggered, "Win");
                AssertFalse(det.OnKeyDown('D', 510).Triggered, "Win+D");
                det.OnKeyUp('D', 530);
                det.OnKeyUp(KeyboardLayout.VK_LWIN, 540);
            }
        }

        private static void TestFastTyping120WpmNeverTriggers()
        {
            // 120 WPM = ~10 chars/sec = 100ms between keydowns, with 35ms two-key rollover overlap
            string sentence = "HELLO WORLD CATS LOVE SLEEPING ON WARM KEYBOARDS";
            CatPawDetector det = new CatPawDetector(SensitivityLevel.Standard);

            long t = 1000;
            int prevVk = 0;
            for (int i = 0; i < sentence.Length; i++)
            {
                char c = sentence[i];
                int vk = (c == ' ') ? KeyboardLayout.VK_SPACE : (int)c;
                PawDetectionResult res = det.OnKeyDown(vk, t);
                AssertFalse(res.Triggered, string.Format("120 WPM typing triggered unexpectedly at char '{0}' (idx={1})", c, i));

                // Release previous key 35ms after next keydown (realistic 2-key rollover)
                if (prevVk != 0)
                {
                    det.OnKeyUp(prevVk, t + 35);
                }
                prevVk = vk;
                t += 100;
            }
            if (prevVk != 0)
            {
                det.OnKeyUp(prevVk, t + 35);
            }
        }

        private static void TestPassphraseExactAndCaseInsensitive()
        {
            UnlockPassphraseMatcher m = new UnlockPassphraseMatcher("cat");
            AssertFalse(m.FeedChar('C', 100), "C");
            AssertEqual(1, m.MatchedPrefixLength, "progress 1");
            AssertFalse(m.FeedChar('A', 200), "A");
            AssertEqual(2, m.MatchedPrefixLength, "progress 2");
            AssertTrue(m.FeedChar('T', 300), "T should unlock");
            AssertEqual(3, m.MatchedPrefixLength, "progress 3");
        }

        private static void TestPassphraseSlidingWindow()
        {
            UnlockPassphraseMatcher m = new UnlockPassphraseMatcher("cat");
            AssertFalse(m.FeedChar('x', 100), "x");
            AssertEqual(0, m.MatchedPrefixLength, "x -> 0");
            AssertFalse(m.FeedChar('c', 150), "c1");
            AssertEqual(1, m.MatchedPrefixLength, "c1 -> 1");
            AssertFalse(m.FeedChar('c', 200), "c2");
            AssertEqual(1, m.MatchedPrefixLength, "cc -> suffix 'c' keeps progress 1");
            AssertFalse(m.FeedChar('a', 250), "a");
            AssertEqual(2, m.MatchedPrefixLength, "ca -> 2");
            AssertTrue(m.FeedChar('t', 300), "cat -> unlock");

            // Repeated prefix pattern "aab"
            UnlockPassphraseMatcher m2 = new UnlockPassphraseMatcher("aab");
            AssertFalse(m2.FeedChar('a', 100), "a1");
            AssertEqual(1, m2.MatchedPrefixLength, "a -> 1");
            AssertFalse(m2.FeedChar('a', 150), "a2");
            AssertEqual(2, m2.MatchedPrefixLength, "aa -> 2");
            AssertFalse(m2.FeedChar('a', 200), "a3");
            AssertEqual(2, m2.MatchedPrefixLength, "aaa -> suffix 'aa' keeps progress 2");
            AssertTrue(m2.FeedChar('b', 250), "aab -> unlock");
        }

        private static void TestPassphraseValidationAndIdleReset()
        {
            string err;
            AssertTrue(UnlockPassphraseMatcher.NormalizeAndValidate("", out err) == null, "Empty rejected");
            AssertTrue(UnlockPassphraseMatcher.NormalizeAndValidate("a", out err) == null, "1-char rejected");
            AssertTrue(UnlockPassphraseMatcher.NormalizeAndValidate("12345678901", out err) == null, "11-char rejected");
            AssertTrue(UnlockPassphraseMatcher.NormalizeAndValidate("cat!", out err) == null, "Symbol rejected");
            AssertEqual("meow99", UnlockPassphraseMatcher.NormalizeAndValidate(" Meow99 ", out err), "Valid normalized");

            UnlockPassphraseMatcher m = new UnlockPassphraseMatcher("cat");
            m.FeedChar('c', 1000);
            AssertEqual(1, m.MatchedPrefixLength, "c matched");
            AssertFalse(m.CheckTimeout(3000, 4500), "Not timed out yet");
            AssertTrue(m.CheckTimeout(6000, 4500), "Should time out after 4.5s");
            AssertEqual(0, m.MatchedPrefixLength, "Progress reset to 0");
        }

        private static void TestHotkeySpecParseFormatAndMatch()
        {
            HotkeySpec spec;
            AssertTrue(HotkeySpec.TryParse("Ctrl + Alt + L", out spec), "Parse Ctrl+Alt+L");
            AssertEqual("Ctrl + Alt + L", spec.ToDisplayString(), "Display format");
            AssertTrue(spec.Matches('L', true, true, false, false), "Exact match");
            AssertFalse(spec.Matches('L', true, true, true, false), "Extra Shift should not match");

            HotkeySpec fnSpec;
            AssertTrue(HotkeySpec.TryParse("ctrl+shift+f12", out fnSpec), "Parse Ctrl+Shift+F12");
            AssertEqual("Ctrl + Shift + F12", fnSpec.ToDisplayString(), "F12 display");

            HotkeySpec bad;
            AssertFalse(HotkeySpec.TryParse("L", out bad), "No modifier must fail");
            AssertFalse(HotkeySpec.TryParse("Ctrl + Alt", out bad), "Modifier-only must fail");
        }

        private static void TestAppSettingsRoundtripAndFaultTolerance()
        {
            DateTime today = new DateTime(2026, 12, 13);
            AppSettings orig = new AppSettings();
            orig.AutoDetectEnabled = false;
            orig.Sensitivity = SensitivityLevel.Gentle;
            orig.LockTouchpad = false;
            orig.LockMouse = true;
            orig.UnlockPassphrase = "Meow7";
            orig.LockHotkey = "Ctrl + Shift + K";
            orig.UnlockHotkey = "Ctrl + Shift + J";
            orig.ShowLockOverlay = false;
            orig.AutoUnlockMinutes = 15;
            orig.TodayBlockedCount = 5;
            orig.LastBlockedDate = "2026-12-13";
            orig.Normalize(today);

            string json = orig.ToJson();
            AppSettings loaded = AppSettings.FromJson(json, today);
            AssertEqual(false, loaded.AutoDetectEnabled, "AutoDetectEnabled");
            AssertEqual(SensitivityLevel.Gentle, loaded.Sensitivity, "Sensitivity");
            AssertEqual(false, loaded.LockTouchpad, "LockTouchpad");
            AssertEqual(true, loaded.LockMouse, "LockMouse");
            AssertEqual("meow7", loaded.UnlockPassphrase, "Passphrase normalized");
            AssertEqual("Ctrl + Shift + K", loaded.LockHotkey, "LockHotkey");
            AssertEqual("Ctrl + Shift + J", loaded.UnlockHotkey, "UnlockHotkey");
            AssertEqual(false, loaded.ShowLockOverlay, "ShowLockOverlay");
            AssertEqual(15, loaded.AutoUnlockMinutes, "AutoUnlockMinutes");
            AssertEqual(5, loaded.TodayBlockedCount, "TodayBlockedCount");

            // Corrupted JSON & bad fields tolerance
            AppSettings badJson = AppSettings.FromJson("{not-valid-json", today);
            AssertEqual("cat", badJson.UnlockPassphrase, "Corrupted JSON fallback passphrase");
            AssertEqual(SensitivityLevel.Standard, badJson.Sensitivity, "Corrupted JSON fallback sensitivity");

            AppSettings invalidValues = AppSettings.FromJson(
                "{\"UnlockPassphrase\":\"!\",\"LockHotkey\":\"bad\",\"AutoUnlockMinutes\":999,\"Sensitivity\":99}",
                today);
            AssertEqual("cat", invalidValues.UnlockPassphrase, "Invalid passphrase normalized");
            AssertEqual("Ctrl + Alt + L", invalidValues.LockHotkey, "Invalid hotkey normalized");
            AssertEqual(0, invalidValues.AutoUnlockMinutes, "Invalid timeout normalized");
            AssertEqual(SensitivityLevel.Standard, invalidValues.Sensitivity, "Invalid sensitivity normalized");
        }

        private static void TestAppSettingsDailyRolloverAndPersistence()
        {
            DateTime day1 = new DateTime(2026, 12, 12);
            DateTime day2 = new DateTime(2026, 12, 13);

            string tempPath = Path.Combine(TestTempRoot(), "CatPawLock_Test_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                AppSettings s = new AppSettings();
                s.LastBlockedDate = "2026-12-12";
                s.TodayBlockedCount = 0;
                s.IncrementBlockedCount(day1);
                s.IncrementBlockedCount(day1);
                AssertEqual(2, s.TodayBlockedCount, "Same-day increment");
                AssertTrue(s.Save(tempPath), "Save settings to disk (LastSaveError=" + s.LastSaveError + ")");

                AppSettings loadedSameDay = AppSettings.Load(tempPath, day1);
                AssertEqual(2, loadedSameDay.TodayBlockedCount, "Reload same day keeps count");

                AppSettings loadedNextDay = AppSettings.Load(tempPath, day2);
                AssertEqual(0, loadedNextDay.TodayBlockedCount, "Next day rolls counter back to 0");
                AssertEqual("2026-12-13", loadedNextDay.LastBlockedDate, "Date updated to today");
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        }

        private sealed class FakeCapture : ICameraCapture
        {
            public bool Result;
            public string LastPath;

            public bool TryCapture(string outputFilePath, int timeoutMs)
            {
                LastPath = outputFilePath;
                if (Result)
                {
                    File.WriteAllBytes(outputFilePath, new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 });
                }
                return Result;
            }
        }

        private static void TestAppSettingsNewFieldsRoundtripAndCompat()
        {
            DateTime today = new DateTime(2026, 12, 13);

            AppSettings s = new AppSettings();
            s.HoldKeyEnabled = false;
            s.HoldKeySeconds = 7;
            s.PhotoOnLock = true;
            s.Normalize(today);

            string json = s.ToJson();
            AppSettings loaded = AppSettings.FromJson(json, today);
            AssertEqual(true, loaded.HoldKeyEnabled, "HoldKeyEnabled roundtrip");
            AssertEqual(4, loaded.HoldKeySeconds, "HoldKeySeconds roundtrip");
            AssertEqual(true, loaded.PhotoOnLock, "PhotoOnLock roundtrip");

            // Old config missing the new fields falls back to defaults.
            AppSettings old = AppSettings.FromJson("{\"UnlockPassphrase\":\"cat\",\"AutoUnlockMinutes\":5}", today);
            AssertEqual(true, old.HoldKeyEnabled, "old config -> hold enabled default");
            AssertEqual(AppSettings.HoldKeySecondsDefault, old.HoldKeySeconds, "old config -> 4s default");
            AssertEqual(false, old.PhotoOnLock, "old config -> photo off default");

            AppSettings migrated = AppSettings.FromJson("{\"AutoDetectEnabled\":true,\"Sensitivity\":2,\"HoldKeyEnabled\":false,\"HoldKeySeconds\":10,\"PhotoOnLock\":true}", today);
            AssertEqual(true, migrated.HoldKeyEnabled, "master switch replaces legacy switch");
            AssertEqual(2, migrated.HoldKeySeconds, "sensitive tier replaces legacy timeout");
            AssertEqual(true, migrated.PhotoOnLock, "preserve camera choice");
        }

        private static void TestHoldTimeoutThresholdBoundary()
        {
            DateTime today = new DateTime(2026, 12, 13);
            int[] thresholds = { 6000, 4000, 2000 };
            for (int tier = 0; tier < thresholds.Length; tier++)
            {
                AppSettings s = new AppSettings { Sensitivity = (SensitivityLevel)tier };
                DetectionEngine engine = new DetectionEngine(s);
                AssertFalse(engine.OnKeyDown('W', 0).Triggered, "initial press");
                AssertFalse(engine.OnKeyDown('W', thresholds[tier] - 1).Triggered, "before threshold");
                AssertEqual(PawTriggerReason.HoldTimeout, engine.CheckHold(thresholds[tier]).Reason, "tier threshold");
            }
            AppSettings off = new AppSettings { AutoDetectEnabled = false };
            off.Normalize(today);
            DetectionEngine offEngine = new DetectionEngine(off);
            AssertFalse(offEngine.OnKeyDown('W', 1000).Triggered, "disabled down");
            AssertFalse(offEngine.OnKeyDown('W', 5000).Triggered, "disabled: held 4s but channel off");
        }

        private static void TestHoldTimeoutMultiKeyAndLatch()
        {
            DateTime today = new DateTime(2026, 12, 13);
            AppSettings s = new AppSettings();
            s.Sensitivity = SensitivityLevel.Standard;
            s.Normalize(today);
            DetectionEngine engine = new DetectionEngine(s);

            // Two non-adjacent keys held: no paw-paw trigger, no hold trigger yet.
            engine.OnKeyDown('Q', 1000);
            engine.OnKeyDown('P', 1500);
            AssertFalse(engine.OnKeyDown('M', 2500).Triggered, "two held keys, none yet past 4s");

            // Q has now been held 4000ms.
            DetectionDecision trigger = engine.OnKeyDown('M', 5000);
            AssertTrue(trigger.Triggered, "multi-key hold should trigger once");
            AssertEqual(PawTriggerReason.HoldTimeout, trigger.Reason, "hold reason on multi-key");

            // Latch: while locked (before Reset), no duplicate trigger.
            AssertFalse(engine.OnKeyDown('F', 4600).Triggered, "latched: no re-trigger");
            AssertFalse(engine.OnKeyDown('G', 4700).Triggered, "latched: no re-trigger 2");

            // Reset models unlock; a fresh hold can trigger again.
            engine.Reset();
            engine.OnKeyDown('Z', 6000);
            DetectionDecision again = engine.OnKeyDown('Z', 10000);
            AssertTrue(again.Triggered, "after reset a new hold triggers again");
        }

        private static void TestHoldTimeoutPausedState()
        {
            DateTime today = new DateTime(2026, 12, 13);
            AppSettings s = new AppSettings();
            s.Sensitivity = SensitivityLevel.Sensitive;
            s.Normalize(today);
            DetectionEngine engine = new DetectionEngine(s);

            engine.Paused = true;
            engine.OnKeyDown('W', 1000);
            AssertFalse(engine.OnKeyDown('W', 5000).Triggered, "paused: held 4s should not trigger");

            engine.Paused = false;
            engine.OnKeyDown('W', 7000);
            DetectionDecision trigger = engine.OnKeyDown('W', 9000);
            AssertTrue(trigger.Triggered, "after unpause a 2s hold triggers");
        }

        private static void TestLogServiceWriteRolloverAndPrivacy()
        {
            string dir = Path.Combine(TestTempRoot(), "CatPawLock_LogTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                LogService log = new LogService(dir, 7, 2 * 1024 * 1024);
                DateTime now = new DateTime(2026, 12, 13, 10, 30, 0, 123);

                log.WriteAt(now, "启动", "程序启动 v" + AppInfo.Version);
                log.WriteAt(now, "解锁", LogFormat.Unlock("短口令", "自动检测-多键并发", 5.4));

                string todayFile = Path.Combine(dir, "CatPawLock-2026-12-13.log");
                AssertTrue(File.Exists(todayFile), "today's log file exists (LastError=" + log.LastError + ")");

                string content = File.ReadAllText(todayFile);
                AssertTrue(content.Contains("2026-12-13T10:30:00.123"), "ISO timestamp written");
                AssertTrue(content.Contains("[启动]"), "startup category written");
                AssertTrue(content.Contains("[解锁]"), "unlock category written");
                AssertTrue(content.Contains("解锁方式=短口令"), "unlock method written");
                AssertTrue(content.Contains("持续=5.4秒"), "duration written");
                AssertFalse(content.Contains("cat"), "passphrase must never reach disk");
                AssertFalse(content.Contains("Key("), "key names must never reach disk");

                // Daily rollover: a different date creates a separate file.
                log.WriteAt(now.AddDays(-2), "启动", "旧日志");
                AssertTrue(File.Exists(Path.Combine(dir, "CatPawLock-2026-12-11.log")), "previous-day file created");

                // Newline injection is neutralized: one write => exactly one line.
                int linesBefore = File.ReadAllLines(todayFile).Length;
                log.WriteAt(now, "信息", "第一行\r\n[解锁] 注入的第二行\r\n第三行");
                int linesAfter = File.ReadAllLines(todayFile).Length;
                AssertEqual(linesBefore + 1, linesAfter, "embedded newlines must not forge extra log lines");

                // Rotation when a single file exceeds its cap.
                string rotDir = Path.Combine(dir, "rotate");
                LogService small = new LogService(rotDir, 7, 64);
                small.WriteAt(now, "信息", "012345678901234567890123456789012345678901234567890");
                small.WriteAt(now, "信息", "second write forces rotation");
                AssertTrue(small.CountLogFiles() >= 2, "oversized file rotated to .1");

                // Cleanup deletes files older than the retention window.
                string cleanDir = Path.Combine(dir, "cleanup");
                LogService cleanup = new LogService(cleanDir, 2, 2 * 1024 * 1024);
                cleanup.WriteAt(now.AddDays(-10), "启动", "very old");
                string oldFile = Path.Combine(cleanDir, "CatPawLock-2026-12-03.log");
                AssertTrue(File.Exists(oldFile), "old file written before cleanup");
                cleanup.WriteAt(now, "启动", "today triggers cleanup");
                AssertFalse(File.Exists(oldFile), "file older than retention deleted");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        private static void TestPhotoServiceDefaultOffAndFailureDegrade()
        {
            AssertFalse(new AppSettings().PhotoOnLock, "camera evidence default off");

            string dir = Path.Combine(TestTempRoot(), "CatPawLock_PhotoTest_" + Guid.NewGuid().ToString("N"));
            string logDir = dir + "_logs";
            try
            {
                // Pre-create the photo dir so the failure-path assertion is about "no file",
                // not about whether the directory exists (the service also ensures it lazily).
                Directory.CreateDirectory(dir);

                LogService logger = new LogService(logDir, 7, 2 * 1024 * 1024);

                // Failure degrade: no camera / timeout -> no file, returns false.
                PhotoService failSvc = new PhotoService(new FakeCapture { Result = false }, dir, logger);
                AssertFalse(failSvc.TryCaptureLockPhoto(), "capture failure returns false");
                AssertEqual(0, Directory.GetFiles(dir, "*.jpg").Length, "no file left after failure");

                // Success path writes a JPEG file.
                PhotoService okSvc = new PhotoService(new FakeCapture { Result = true }, dir, logger);
                string first = Guid.NewGuid().ToString("N");
                AssertTrue(okSvc.TryCaptureLockPhoto(first), "capture success returns true");
                string[] files = Directory.GetFiles(dir, "*.jpg");
                AssertEqual(1, files.Length, "one evidence photo written");
                AssertTrue(File.ReadAllBytes(files[0]).Length > 0, "photo has content");

                AssertEqual(files[0], okSvc.FindPhotoForAssociation(first), "exact lock photo");
                string second = Guid.NewGuid().ToString("N");
                AssertTrue(okSvc.TryCaptureLockPhoto(second), "second capture");
                AssertFalse(okSvc.FindPhotoForAssociation(second) == files[0], "separate photos");
                okSvc.ClearAll();
                AssertEqual(string.Empty, okSvc.FindPhotoForAssociation(first), "cleared photo");

                // Retention prune (max files).
                string pruneDir = Path.Combine(dir, "prune");
                Directory.CreateDirectory(pruneDir);
                for (int i = 0; i < 5; i++)
                {
                    File.WriteAllBytes(Path.Combine(pruneDir, "CatPawLock-" + i.ToString("D4") + ".jpg"), new byte[] { 1 });
                }
                PhotoService pruner = new PhotoService(null, pruneDir, logger, 2, long.MaxValue);
                int removed = pruner.PruneOldPhotos();
                AssertEqual(3, removed, "pruned 3 of 5");
                AssertEqual(2, Directory.GetFiles(pruneDir, "*.jpg").Length, "2 remain after prune");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                if (Directory.Exists(logDir)) Directory.Delete(logDir, true);
            }
        }
    }
}
