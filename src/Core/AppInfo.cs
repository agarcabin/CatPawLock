using System;

namespace CatPawLock.Core
{
    /// <summary>
    /// Centralized product identity so the version bump lands in one place.
    /// </summary>
    public static class AppInfo
    {
        public const string ProductName = "CatPawLock";
        public const string Version = "1.0.1";

        public static string Title
        {
            get { return ProductName + " v" + Version + " · 防猫踩键盘"; }
        }
    }
}
