using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace CatPawLock.Core
{
    /// <summary>
    /// Privacy-safe plain-text file logger.
    ///
    /// Design rules:
    ///  * Every line carries an ISO-8601 local timestamp and a fixed event category.
    ///  * Callers pass only pre-sanitized, structured messages (reason categories, method
    ///    names, numeric durations). No keystrokes, passphrases or window titles may ever
    ///    be passed in — this class additionally neutralises newlines and control chars.
    ///  * Files roll over per day into "%LOCALAPPDATA%\CatPawLock\logs\".
    ///  * A single daily file is capped (~2 MB); oversized files rotate to ".1"/".2" and the
    ///    oldest rotation is dropped. Files older than the retention window are deleted.
    /// </summary>
    public sealed class LogService
    {
        public const int DefaultRetentionDays = 7;
        public const long DefaultMaxFileBytes = 2L * 1024 * 1024;

        private const string FilePrefix = "CatPawLock-";
        private const string FileExtension = ".log";
        private const string DateFormat = "yyyy-MM-dd";
        private const int MaxRotation = 2;

        private readonly string _directory;
        private readonly int _retentionDays;
        private readonly long _maxFileBytes;
        private readonly object _sync = new object();
        private string _lastError;

        public LogService(string directory, int retentionDays, long maxFileBytes)
        {
            _directory = string.IsNullOrWhiteSpace(directory)
                ? DefaultDirectory
                : directory;
            _retentionDays = retentionDays > 0 ? retentionDays : DefaultRetentionDays;
            _maxFileBytes = maxFileBytes > 0 ? maxFileBytes : DefaultMaxFileBytes;
        }

        public LogService(string directory)
            : this(directory, DefaultRetentionDays, DefaultMaxFileBytes)
        {
        }

        public static string DefaultDirectory
        {
            get
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(Path.Combine(localAppData, "CatPawLock"), "logs");
            }
        }

        public static LogService CreateDefault()
        {
            return new LogService(DefaultDirectory, DefaultRetentionDays, DefaultMaxFileBytes);
        }

        public string DirectoryPath
        {
            get { return _directory; }
        }

        /// <summary>
        /// The most recent failure message, if the last write was swallowed (empty when it succeeded).
        /// Exposed so tests and diagnostics can report the real cause instead of a silent no-op.
        /// </summary>
        public string LastError
        {
            get { lock (_sync) { return _lastError ?? string.Empty; } }
        }

        public void WriteStartup(string message)
        {
            Write("启动", message);
        }

        public void WriteLock(string message)
        {
            Write("锁定", message);
        }

        public void WriteUnlock(string message)
        {
            Write("解锁", message);
        }

        public void WritePhoto(string message)
        {
            Write("拍照", message);
        }

        public void WriteInfo(string message)
        {
            Write("信息", message);
        }

        public void WriteError(string message)
        {
            Write("错误", message);
        }

        public void Write(string category, string message)
        {
            WriteAt(DateTime.Now, category, message);
        }

        /// <summary>
        /// Testable core: writes a single line for an explicit wall-clock time.
        /// </summary>
        public void WriteAt(DateTime now, string category, string message)
        {
            string safeCategory = Sanitize(category);
            string safeMessage = Sanitize(message);
            string stamp = now.ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture);
            string line = stamp + " [" + safeCategory + "] " + safeMessage;

            lock (_sync)
            {
                try
                {
                    EnsureDirectory();
                    string filePath = GetFilePathForDate(now);
                    RotateIfNeeded(filePath);
                    File.AppendAllText(filePath, line + Environment.NewLine, Encoding.UTF8);
                    CleanupOldFiles(now);
                    _lastError = null;
                }
                catch (Exception ex)
                {
                    // Logging must never take the app down (disk full, permission denied, etc.),
                    // but keep the reason for diagnostics.
                    _lastError = ex.Message;
                }
            }
        }

        /// <summary>
        /// Returns up to <paramref name="maxLines"/> of the most recent log lines,
        /// newest file first, newest line last (chronological order within the result).
        /// </summary>
        public string[] ReadRecentLines(int maxLines)
        {
            return ReadRecentLines(maxLines, null);
        }

        public string[] ReadRecentLines(int maxLines, Predicate<string> filter)
        {
            if (maxLines <= 0)
            {
                return new string[0];
            }

            lock (_sync)
            {
                return ToOldestFirst(ListLogFilesNewestFirst(), maxLines, filter);
            }
        }

        private string[] ToOldestFirst(string[] filesNewestFirst, int maxLines, Predicate<string> filter)
        {
            List<string> collected = new List<string>();
            foreach (string file in filesNewestFirst)
            {
                try
                {
                    string[] lines = File.ReadAllLines(file, Encoding.UTF8);
                    for (int j = lines.Length - 1; j >= 0 && collected.Count < maxLines; j--)
                        if (filter == null || filter(lines[j])) collected.Add(lines[j]);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                if (collected.Count == maxLines) break;
            }
            collected.Reverse();
            return collected.ToArray();
        }

        public int CountLogFiles()
        {
            lock (_sync)
            {
                if (!Directory.Exists(_directory))
                {
                    return 0;
                }
                string[] files = Directory.GetFiles(_directory, FilePrefix + "*" + FileExtension + "*");
                return files.Length;
            }
        }

        private string[] ListLogFilesNewestFirst()
        {
            if (!Directory.Exists(_directory))
            {
                return new string[0];
            }

            string[] files = Directory.GetFiles(_directory, FilePrefix + "*" + FileExtension + "*");
            Array.Sort(files, delegate(string left, string right)
            {
                string l = Path.GetFileName(left);
                string r = Path.GetFileName(right);
                int day = string.CompareOrdinal(r.Split('.')[0], l.Split('.')[0]);
                return day == 0 ? string.CompareOrdinal(l, r) : day;
            });
            return files;
        }

        private string GetFilePathForDate(DateTime date)
        {
            return Path.Combine(_directory, FilePrefix + date.ToString(DateFormat, CultureInfo.InvariantCulture) + FileExtension);
        }

        private void RotateIfNeeded(string filePath)
        {
            FileInfo info;
            try
            {
                info = new FileInfo(filePath);
            }
            catch
            {
                return;
            }

            if (!info.Exists || info.Length < _maxFileBytes)
            {
                return;
            }

            try
            {
                string p2 = filePath + "." + MaxRotation;
                if (File.Exists(p2))
                {
                    File.Delete(p2);
                }

                string p1 = filePath + ".1";
                if (File.Exists(p1))
                {
                    File.Move(p1, p2);
                }

                File.Move(filePath, p1);
            }
            catch
            {
                // Rotation failure is non-fatal; the next write will retry.
            }
        }

        private void CleanupOldFiles(DateTime now)
        {
            if (!Directory.Exists(_directory))
            {
                return;
            }

            DateTime cutoff = now.Date.AddDays(-(_retentionDays - 1));
            string[] files;
            try
            {
                files = Directory.GetFiles(_directory, FilePrefix + "*" + FileExtension + "*");
            }
            catch
            {
                return;
            }

            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                DateTime fileDate;
                if (!TryParseDateFromName(name, out fileDate))
                {
                    // Fall back to last-write time when the name cannot be parsed.
                    try
                    {
                        fileDate = File.GetLastWriteTime(files[i]).Date;
                    }
                    catch
                    {
                        continue;
                    }
                }

                if (fileDate < cutoff)
                {
                    try
                    {
                        File.Delete(files[i]);
                    }
                    catch
                    {
                    }
                }
            }
        }

        private static bool TryParseDateFromName(string fileName, out DateTime date)
        {
            date = DateTime.MinValue;
            if (string.IsNullOrEmpty(fileName))
            {
                return false;
            }

            string stem = fileName;
            if (!stem.StartsWith(FilePrefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            stem = stem.Substring(FilePrefix.Length);

            int dotIdx = stem.IndexOf('.');
            if (dotIdx >= 0)
            {
                stem = stem.Substring(0, dotIdx);
            }

            return DateTime.TryParseExact(stem, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        private static string Sanitize(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            StringBuilder sb = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r' || c == '\n')
                {
                    sb.Append(' ');
                }
                else if (c < ' ' || c == '\u007F')
                {
                    // Drop other control characters entirely (privacy & log-integrity hardening).
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private void EnsureDirectory()
        {
            if (!Directory.Exists(_directory))
            {
                Directory.CreateDirectory(_directory);
            }
        }
    }
}
