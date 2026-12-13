using System;
using Microsoft.Win32;

namespace CatPawLock.Core
{
    public static class StartupManager
    {
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppValueName = "CatPawLock";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false))
                {
                    if (key == null)
                    {
                        return false;
                    }
                    object val = key.GetValue(AppValueName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool SetEnabled(bool enabled, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, true))
                {
                    if (key == null)
                    {
                        return false;
                    }

                    if (enabled)
                    {
                        if (string.IsNullOrWhiteSpace(exePath))
                        {
                            return false;
                        }
                        string command = string.Format("\"{0}\" --minimized", exePath);
                        key.SetValue(AppValueName, command, RegistryValueKind.String);
                    }
                    else
                    {
                        if (key.GetValue(AppValueName) != null)
                        {
                            key.DeleteValue(AppValueName, false);
                        }
                    }

                    return true;
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
