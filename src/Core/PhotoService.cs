using System;
using System.IO;

namespace CatPawLock.Core
{
    /// <summary>
    /// Abstraction over a single-frame camera capture so tests can inject a fake and the
    /// real DirectShow implementation stays behind an interface (no hardware dependency).
    /// Implementations must enforce their own timeout (the contract is ~3 s) and return
    /// false on any failure — no camera, device busy, timeout, etc.
    /// </summary>
    public interface ICameraCapture
    {
        bool TryCapture(string outputFilePath, int timeoutMs);
    }

    /// <summary>
    /// Owns the "photo as evidence on lock" workflow: timestamped JPEG filenames,
    /// local-only storage under "%LOCALAPPDATA%\CatPawLock\photos\", retention pruning
    /// (max files / max total bytes), clear-all, and silent degrade + logging on failure.
    /// No network access of any kind.
    /// </summary>
    public sealed class PhotoService
    {
        public const int DefaultMaxFiles = 200;
        public const long DefaultMaxTotalBytes = 500L * 1024 * 1024;
        public const int CaptureTimeoutMs = 3000;

        private readonly ICameraCapture _capture;
        private readonly string _directory;
        private readonly LogService _logger;
        private readonly int _maxFiles;
        private readonly long _maxTotalBytes;
        private readonly object _sync = new object();
        private int _sequence;

        public PhotoService(ICameraCapture capture, string directory, LogService logger)
            : this(capture, directory, logger, DefaultMaxFiles, DefaultMaxTotalBytes)
        {
        }

        public PhotoService(ICameraCapture capture, string directory, LogService logger, int maxFiles, long maxTotalBytes)
        {
            _capture = capture;
            _directory = string.IsNullOrWhiteSpace(directory) ? DefaultDirectory : directory;
            _logger = logger;
            _maxFiles = maxFiles > 0 ? maxFiles : DefaultMaxFiles;
            _maxTotalBytes = maxTotalBytes > 0 ? maxTotalBytes : DefaultMaxTotalBytes;
        }

        public static string DefaultDirectory
        {
            get
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(Path.Combine(localAppData, "CatPawLock"), "photos");
            }
        }

        public string DirectoryPath
        {
            get { return _directory; }
        }

        /// <summary>
        /// Takes one evidence photo (already on a background thread in production).
        /// Never throws; failures are logged and swallowed.
        /// </summary>
        public bool TryCaptureLockPhoto()
        {
            return TryCaptureLockPhoto(null);
        }

        public bool TryCaptureLockPhoto(string associationId)
        {
            lock (_sync)
            {
                try
                {
                    EnsureDirectory();
                    DateTime now = DateTime.Now;
                    string fileName = string.IsNullOrWhiteSpace(associationId)
                        ? BuildTimestampedFileName(now)
                        : BuildAssociatedFileName(associationId, now);
                    string filePath = Path.Combine(_directory, fileName);
                    if (File.Exists(filePath))
                    {
                        fileName = "CatPawLock-" + now.ToString("yyyyMMdd-HHmmss-fff") + "-" + (++_sequence).ToString("D3") + ".jpg";
                        filePath = Path.Combine(_directory, fileName);
                    }

                    bool ok = _capture != null && _capture.TryCapture(filePath, CaptureTimeoutMs);
                    if (ok && File.Exists(filePath) && new FileInfo(filePath).Length > 0)
                    {
                        if (_logger != null)
                        {
                            _logger.WritePhoto("已保存照片 " + fileName);
                        }
                    }
                    else
                    {
                        TryDelete(filePath);
                        if (_logger != null)
                        {
                            _logger.WritePhoto("拍照未成功（无摄像头/被占用/超时，已静默跳过）");
                        }
                    }

                    PruneOldPhotos();
                    return ok && File.Exists(filePath);
                }
                catch
                {
                    if (_logger != null)
                    {
                        _logger.WritePhoto("拍照异常，已静默跳过");
                    }
                    return false;
                }
            }
        }

        public int PruneOldPhotos()
        {
            lock (_sync)
            {
                if (!Directory.Exists(_directory))
                {
                    return 0;
                }

                int removed = 0;
                string[] files;
                try
                {
                    files = Directory.GetFiles(_directory, "*.jpg", SearchOption.TopDirectoryOnly);
                }
                catch
                {
                    return 0;
                }

                Array.Sort(files, StringComparer.OrdinalIgnoreCase);

                // Retention by total size.
                long totalBytes = 0;
                for (int i = 0; i < files.Length; i++)
                {
                    totalBytes += SafeLength(files[i]);
                }

                // Oldest first: drop from the front until both limits are satisfied.
                int keep = files.Length;
                while (keep > 0 && (keep > _maxFiles || totalBytes > _maxTotalBytes))
                {
                    totalBytes -= SafeLength(files[files.Length - keep]);
                    keep--;
                }

                for (int i = 0; i < files.Length - keep; i++)
                {
                    if (TryDelete(files[i]))
                    {
                        removed++;
                    }
                }

                return removed;
            }
        }

        public int ClearAll()
        {
            lock (_sync)
            {
                if (!Directory.Exists(_directory))
                {
                    return 0;
                }

                int removed = 0;
                string[] files;
                try
                {
                    files = Directory.GetFiles(_directory, "*.jpg", SearchOption.TopDirectoryOnly);
                }
                catch
                {
                    return 0;
                }

                for (int i = 0; i < files.Length; i++)
                {
                    if (TryDelete(files[i]))
                    {
                        removed++;
                    }
                }
                return removed;
            }
        }

        public static string BuildTimestampedFileName(DateTime now)
        {
            return "CatPawLock-" + now.ToString("yyyyMMdd-HHmmss-fff") + ".jpg";
        }

        public static string BuildAssociatedFileName(string associationId, DateTime now)
        {
            return "CatPawLock-" + now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.ParseExact(associationId, "N").ToString("N") + ".jpg";
        }

        public string FindPhotoForAssociation(string associationId)
        {
            if (string.IsNullOrWhiteSpace(associationId) || !Directory.Exists(_directory))
            {
                return string.Empty;
            }
            try
            {
                Guid id;
                string pattern;
                if (Guid.TryParseExact(associationId, "N", out id))
                    pattern = "CatPawLock-*-" + id.ToString("N") + ".jpg";
                else
                {
                    DateTime legacy;
                    if (!DateTime.TryParseExact(associationId, "yyyyMMdd-HHmmss-fff",
                        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out legacy))
                        return string.Empty;
                    pattern = "CatPawLock-" + associationId + "-*.jpg";
                }
                string[] files = Directory.GetFiles(_directory, pattern, SearchOption.TopDirectoryOnly);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                return files.Length == 0 ? string.Empty : files[files.Length - 1];
            }
            catch
            {
                return string.Empty;
            }
        }

        private static long SafeLength(string path)
        {
            try
            {
                return new FileInfo(path).Length;
            }
            catch
            {
                return 0;
            }
        }

        private static bool TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                return true;
            }
            catch
            {
                return false;
            }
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
