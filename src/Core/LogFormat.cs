using System;
using System.Globalization;

namespace CatPawLock.Core
{
    /// <summary>
    /// Builds the fixed, privacy-safe text fragments written to the log. These helpers only
    /// accept pre-sanitized categories/methods and numeric durations — never keystrokes,
    /// passphrases or window titles — so the unit tests can assert the invariant directly.
    /// </summary>
    public static class LogFormat
    {
        public static string Lock(string reasonCategory, string detail)
        {
            return "锁定原因=" + NullSafe(reasonCategory) + "; 详情=" + NullSafe(detail);
        }

        public static string Unlock(string method, string reasonCategory, double durationSeconds)
        {
            return "解锁方式=" + NullSafe(method)
                + "; 锁定原因=" + NullSafe(reasonCategory)
                + "; 持续=" + durationSeconds.ToString("F1", CultureInfo.InvariantCulture) + "秒";
        }

        private static string NullSafe(string value)
        {
            return value ?? string.Empty;
        }
    }
}
