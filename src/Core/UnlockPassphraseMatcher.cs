using System;
using System.Text;

namespace CatPawLock.Core
{
    public sealed class UnlockPassphraseMatcher
    {
        public const int MinLength = 2;
        public const int MaxLength = 10;
        public const string DefaultPassphrase = "cat";

        private string _targetLower;
        private readonly StringBuilder _buffer = new StringBuilder();
        private long _lastCharTimeMs;
        private int _matchedPrefixLength;

        public UnlockPassphraseMatcher(string passphrase)
        {
            SetPassphrase(passphrase);
        }

        public string Passphrase
        {
            get { return _targetLower; }
        }

        public int TargetLength
        {
            get { return _targetLower.Length; }
        }

        public int MatchedPrefixLength
        {
            get { return _matchedPrefixLength; }
        }

        public static string NormalizeAndValidate(string raw, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(raw))
            {
                error = "口令不能为空";
                return null;
            }

            string trimmed = raw.Trim();
            if (trimmed.Length < MinLength || trimmed.Length > MaxLength)
            {
                error = string.Format("口令长度需为 {0}–{1} 位", MinLength, MaxLength);
                return null;
            }

            StringBuilder sb = new StringBuilder(trimmed.Length);
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                bool isAlphaNum = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9');
                if (!isAlphaNum)
                {
                    error = "仅支持英文字母或数字";
                    return null;
                }
                sb.Append(char.ToLowerInvariant(c));
            }

            return sb.ToString();
        }

        public void SetPassphrase(string passphrase)
        {
            string error;
            string normalized = NormalizeAndValidate(passphrase, out error);
            _targetLower = normalized ?? DefaultPassphrase;
            Reset();
        }

        public void Reset()
        {
            _buffer.Length = 0;
            _matchedPrefixLength = 0;
            _lastCharTimeMs = 0;
        }

        public bool CheckTimeout(long nowMs, long idleResetMs)
        {
            if (_matchedPrefixLength > 0 && _lastCharTimeMs > 0 && nowMs - _lastCharTimeMs > idleResetMs)
            {
                Reset();
                return true;
            }
            return false;
        }

        public bool FeedChar(char inputChar, long timestampMs)
        {
            char lower = char.ToLowerInvariant(inputChar);
            bool valid = (lower >= 'a' && lower <= 'z') || (lower >= '0' && lower <= '9');
            if (!valid)
            {
                return false;
            }

            _lastCharTimeMs = timestampMs;
            _buffer.Append(lower);

            int maxKeep = _targetLower.Length;
            if (_buffer.Length > maxKeep)
            {
                _buffer.Remove(0, _buffer.Length - maxKeep);
            }

            string window = _buffer.ToString();
            if (string.Equals(window, _targetLower, StringComparison.Ordinal))
            {
                _matchedPrefixLength = _targetLower.Length;
                return true;
            }

            // Compute longest suffix of window that matches a prefix of _targetLower
            int best = 0;
            int maxPossible = Math.Min(window.Length, _targetLower.Length - 1);
            for (int len = maxPossible; len >= 1; len--)
            {
                bool match = true;
                int startOffset = window.Length - len;
                for (int i = 0; i < len; i++)
                {
                    if (window[startOffset + i] != _targetLower[i])
                    {
                        match = false;
                        break;
                    }
                }
                if (match)
                {
                    best = len;
                    break;
                }
            }

            _matchedPrefixLength = best;
            return false;
        }
    }
}
