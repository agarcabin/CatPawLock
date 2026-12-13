using System;
using System.Collections.Generic;

namespace CatPawLock.Core
{
    public sealed class HotkeySpec : IEquatable<HotkeySpec>
    {
        public bool Ctrl { get; set; }
        public bool Alt { get; set; }
        public bool Shift { get; set; }
        public bool Win { get; set; }
        public int KeyCode { get; set; }

        public HotkeySpec()
        {
        }

        public HotkeySpec(bool ctrl, bool alt, bool shift, bool win, int keyCode)
        {
            Ctrl = ctrl;
            Alt = alt;
            Shift = shift;
            Win = win;
            KeyCode = keyCode;
        }

        public static HotkeySpec DefaultLock()
        {
            return new HotkeySpec(true, true, false, false, 'L');
        }

        public static HotkeySpec DefaultUnlock()
        {
            return new HotkeySpec(true, true, false, false, 'U');
        }

        public bool IsValid
        {
            get
            {
                bool hasModifier = Ctrl || Alt || Shift || Win;
                return hasModifier && KeyCode > 0 && !KeyboardLayout.IsModifierKey(KeyCode);
            }
        }

        public bool Matches(int vkCode, bool ctrlDown, bool altDown, bool shiftDown, bool winDown)
        {
            if (!IsValid)
            {
                return false;
            }

            return vkCode == KeyCode
                && Ctrl == ctrlDown
                && Alt == altDown
                && Shift == shiftDown
                && Win == winDown;
        }

        public string ToDisplayString()
        {
            if (!IsValid)
            {
                return "未设置";
            }

            List<string> parts = new List<string>();
            if (Ctrl) parts.Add("Ctrl");
            if (Alt) parts.Add("Alt");
            if (Shift) parts.Add("Shift");
            if (Win) parts.Add("Win");
            parts.Add(KeyboardLayout.FormatKeyName(KeyCode));
            return string.Join(" + ", parts.ToArray());
        }

        public string ToCompactString()
        {
            if (!IsValid)
            {
                return "未设置";
            }

            List<string> parts = new List<string>();
            if (Ctrl) parts.Add("Ctrl");
            if (Alt) parts.Add("Alt");
            if (Shift) parts.Add("Shift");
            if (Win) parts.Add("Win");
            parts.Add(KeyboardLayout.FormatKeyName(KeyCode));
            return string.Join("+", parts.ToArray());
        }

        public static bool TryParse(string text, out HotkeySpec spec)
        {
            spec = null;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            string[] tokens = text.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            bool ctrl = false;
            bool alt = false;
            bool shift = false;
            bool win = false;
            int vk = 0;

            for (int i = 0; i < tokens.Length; i++)
            {
                string t = tokens[i].Trim();
                if (string.Equals(t, "Ctrl", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(t, "Control", StringComparison.OrdinalIgnoreCase))
                {
                    ctrl = true;
                }
                else if (string.Equals(t, "Alt", StringComparison.OrdinalIgnoreCase))
                {
                    alt = true;
                }
                else if (string.Equals(t, "Shift", StringComparison.OrdinalIgnoreCase))
                {
                    shift = true;
                }
                else if (string.Equals(t, "Win", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(t, "Windows", StringComparison.OrdinalIgnoreCase))
                {
                    win = true;
                }
                else
                {
                    int parsedVk;
                    if (!TryParseKeyToken(t, out parsedVk))
                    {
                        return false;
                    }
                    vk = parsedVk;
                }
            }

            HotkeySpec candidate = new HotkeySpec(ctrl, alt, shift, win, vk);
            if (!candidate.IsValid)
            {
                return false;
            }

            spec = candidate;
            return true;
        }

        private static bool TryParseKeyToken(string token, out int vkCode)
        {
            vkCode = 0;
            if (string.IsNullOrEmpty(token))
            {
                return false;
            }

            if (token.Length == 1)
            {
                char c = char.ToUpperInvariant(token[0]);
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                {
                    vkCode = (int)c;
                    return true;
                }
                switch (c)
                {
                    case '-': vkCode = KeyboardLayout.VK_OEM_MINUS; return true;
                    case '=': vkCode = KeyboardLayout.VK_OEM_PLUS; return true;
                    case '[': vkCode = KeyboardLayout.VK_OEM_4; return true;
                    case ']': vkCode = KeyboardLayout.VK_OEM_6; return true;
                    case ';': vkCode = KeyboardLayout.VK_OEM_1; return true;
                    case '\'': vkCode = KeyboardLayout.VK_OEM_7; return true;
                    case ',': vkCode = KeyboardLayout.VK_OEM_COMMA; return true;
                    case '.': vkCode = KeyboardLayout.VK_OEM_PERIOD; return true;
                    case '/': vkCode = KeyboardLayout.VK_OEM_2; return true;
                    case '`': vkCode = KeyboardLayout.VK_OEM_3; return true;
                    case '\\': vkCode = KeyboardLayout.VK_OEM_5; return true;
                }
            }

            if ((token[0] == 'F' || token[0] == 'f') && token.Length >= 2 && token.Length <= 3)
            {
                int fn;
                if (int.TryParse(token.Substring(1), out fn) && fn >= 1 && fn <= 12)
                {
                    vkCode = 0x6F + fn;
                    return true;
                }
            }

            string upper = token.ToUpperInvariant();
            switch (upper)
            {
                case "SPACE": vkCode = KeyboardLayout.VK_SPACE; return true;
                case "ENTER":
                case "RETURN": vkCode = KeyboardLayout.VK_RETURN; return true;
                case "TAB": vkCode = KeyboardLayout.VK_TAB; return true;
                case "BACKSPACE": vkCode = KeyboardLayout.VK_BACK; return true;
                case "ESC":
                case "ESCAPE": vkCode = KeyboardLayout.VK_ESCAPE; return true;
                case "INS":
                case "INSERT": vkCode = KeyboardLayout.VK_INSERT; return true;
                case "DEL":
                case "DELETE": vkCode = KeyboardLayout.VK_DELETE; return true;
                case "HOME": vkCode = KeyboardLayout.VK_HOME; return true;
                case "END": vkCode = KeyboardLayout.VK_END; return true;
                case "PGUP": vkCode = KeyboardLayout.VK_PRIOR; return true;
                case "PGDN": vkCode = KeyboardLayout.VK_NEXT; return true;
                case "UP": vkCode = KeyboardLayout.VK_UP; return true;
                case "DOWN": vkCode = KeyboardLayout.VK_DOWN; return true;
                case "LEFT": vkCode = KeyboardLayout.VK_LEFT; return true;
                case "RIGHT": vkCode = KeyboardLayout.VK_RIGHT; return true;
            }

            return false;
        }

        public bool Equals(HotkeySpec other)
        {
            if (ReferenceEquals(other, null)) return false;
            return Ctrl == other.Ctrl
                && Alt == other.Alt
                && Shift == other.Shift
                && Win == other.Win
                && KeyCode == other.KeyCode;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as HotkeySpec);
        }

        public override int GetHashCode()
        {
            int hash = KeyCode;
            if (Ctrl) hash ^= 0x1000;
            if (Alt) hash ^= 0x2000;
            if (Shift) hash ^= 0x4000;
            if (Win) hash ^= 0x8000;
            return hash;
        }

        public override string ToString()
        {
            return ToDisplayString();
        }
    }
}
