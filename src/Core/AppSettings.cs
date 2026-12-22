using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace CatPawLock.Core
{
    public sealed class AppSettings
    {
        public bool AutoDetectEnabled { get; set; }
        public SensitivityLevel Sensitivity { get; set; }
        public bool HoldKeyEnabled { get; set; }
        public int HoldKeySeconds { get; set; }
        public bool PhotoOnLock { get; set; }
        public bool LockTouchpad { get; set; }
        public bool LockMouse { get; set; }
        public string UnlockPassphrase { get; set; }
        public string LockHotkey { get; set; }
        public string UnlockHotkey { get; set; }
        public bool ShowLockOverlay { get; set; }
        public int AutoUnlockMinutes { get; set; }
        public bool LaunchAtStartup { get; set; }
        public int TodayBlockedCount { get; set; }
        public string LastBlockedDate { get; set; }

        [NonSerialized]
        private string _lastSaveError;

        /// <summary>
        /// Most recent Save failure message (empty when the last save succeeded). Not serialized.
        /// </summary>
        [System.Web.Script.Serialization.ScriptIgnore]
        public string LastSaveError
        {
            get { return _lastSaveError ?? string.Empty; }
        }

        public const int HoldKeySecondsMin = 1;
        public const int HoldKeySecondsMax = 10;
        public const int HoldKeySecondsDefault = 4;

        public int GetHoldTimeoutSeconds()
        {
            return SensitivityProfile.FromLevel(Sensitivity).HoldTimeoutSeconds;
        }

        public AppSettings()
        {
            AutoDetectEnabled = true;
            Sensitivity = SensitivityLevel.Standard;
            HoldKeyEnabled = true;
            HoldKeySeconds = HoldKeySecondsDefault;
            PhotoOnLock = false;
            LockTouchpad = true;
            LockMouse = false;
            UnlockPassphrase = UnlockPassphraseMatcher.DefaultPassphrase;
            LockHotkey = HotkeySpec.DefaultLock().ToDisplayString();
            UnlockHotkey = HotkeySpec.DefaultUnlock().ToDisplayString();
            ShowLockOverlay = true;
            AutoUnlockMinutes = 0;
            LaunchAtStartup = false;
            TodayBlockedCount = 0;
            LastBlockedDate = DateTime.Today.ToString("yyyy-MM-dd");
        }

        public static string DefaultSettingsPath
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return Path.Combine(Path.Combine(appData, "CatPawLock"), "settings.json");
            }
        }

        public void Normalize(DateTime today)
        {
            if (!Enum.IsDefined(typeof(SensitivityLevel), Sensitivity))
            {
                Sensitivity = SensitivityLevel.Standard;
            }

            string err;
            string normalizedPhrase = UnlockPassphraseMatcher.NormalizeAndValidate(UnlockPassphrase, out err);
            UnlockPassphrase = normalizedPhrase ?? UnlockPassphraseMatcher.DefaultPassphrase;

            HotkeySpec parsedLock;
            if (!HotkeySpec.TryParse(LockHotkey, out parsedLock))
            {
                parsedLock = HotkeySpec.DefaultLock();
            }
            LockHotkey = parsedLock.ToDisplayString();

            HotkeySpec parsedUnlock;
            if (!HotkeySpec.TryParse(UnlockHotkey, out parsedUnlock))
            {
                parsedUnlock = HotkeySpec.DefaultUnlock();
            }
            UnlockHotkey = parsedUnlock.ToDisplayString();

            if (AutoUnlockMinutes != 0 && AutoUnlockMinutes != 5 && AutoUnlockMinutes != 15 && AutoUnlockMinutes != 30)
            {
                AutoUnlockMinutes = 0;
            }

            // v1.1 folds the old independent hold-key switch and timer into sensitivity.
            // Keep reading old fields so existing settings migrate without losing the file.
            HoldKeyEnabled = AutoDetectEnabled;
            HoldKeySeconds = GetHoldTimeoutSeconds();

            string todayStr = today.ToString("yyyy-MM-dd");
            if (!string.Equals(LastBlockedDate, todayStr, StringComparison.Ordinal))
            {
                TodayBlockedCount = 0;
                LastBlockedDate = todayStr;
            }
            else if (TodayBlockedCount < 0)
            {
                TodayBlockedCount = 0;
            }
        }

        public void IncrementBlockedCount(DateTime today)
        {
            Normalize(today);
            TodayBlockedCount++;
        }

        public HotkeySpec GetLockHotkeySpec()
        {
            HotkeySpec spec;
            return HotkeySpec.TryParse(LockHotkey, out spec) ? spec : HotkeySpec.DefaultLock();
        }

        public HotkeySpec GetUnlockHotkeySpec()
        {
            HotkeySpec spec;
            return HotkeySpec.TryParse(UnlockHotkey, out spec) ? spec : HotkeySpec.DefaultUnlock();
        }

        public string ToJson()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            return serializer.Serialize(this);
        }

        public static AppSettings FromJson(string json, DateTime today)
        {
            AppSettings settings = null;
            if (!string.IsNullOrWhiteSpace(json))
            {
                try
                {
                    JavaScriptSerializer serializer = new JavaScriptSerializer();
                    settings = serializer.Deserialize<AppSettings>(json);
                }
                catch
                {
                    settings = null;
                }
            }

            if (settings == null)
            {
                settings = new AppSettings();
            }

            settings.Normalize(today);
            return settings;
        }

        public static AppSettings Load(string path, DateTime today)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                AppSettings defaults = new AppSettings();
                defaults.Normalize(today);
                return defaults;
            }

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                return FromJson(json, today);
            }
            catch
            {
                AppSettings fallback = new AppSettings();
                fallback.Normalize(today);
                return fallback;
            }
        }

        public bool Save(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string tempPath = path + ".tmp";
                File.WriteAllText(tempPath, ToJson(), Encoding.UTF8);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(tempPath, path);
                _lastSaveError = null;
                return true;
            }
            catch (Exception ex)
            {
                _lastSaveError = ex.Message;
                return false;
            }
        }

        public AppSettings Clone()
        {
            AppSettings copy = new AppSettings();
            copy.AutoDetectEnabled = AutoDetectEnabled;
            copy.Sensitivity = Sensitivity;
            copy.HoldKeyEnabled = HoldKeyEnabled;
            copy.HoldKeySeconds = HoldKeySeconds;
            copy.PhotoOnLock = PhotoOnLock;
            copy.LockTouchpad = LockTouchpad;
            copy.LockMouse = LockMouse;
            copy.UnlockPassphrase = UnlockPassphrase;
            copy.LockHotkey = LockHotkey;
            copy.UnlockHotkey = UnlockHotkey;
            copy.ShowLockOverlay = ShowLockOverlay;
            copy.AutoUnlockMinutes = AutoUnlockMinutes;
            copy.LaunchAtStartup = LaunchAtStartup;
            copy.TodayBlockedCount = TodayBlockedCount;
            copy.LastBlockedDate = LastBlockedDate;
            return copy;
        }
    }
}
