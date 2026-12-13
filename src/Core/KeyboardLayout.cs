using System;
using System.Collections.Generic;

namespace CatPawLock.Core
{
    public struct KeyCoord
    {
        public double Row;
        public double ColStart;
        public double ColEnd;

        public KeyCoord(double row, double col)
        {
            Row = row;
            ColStart = col;
            ColEnd = col;
        }

        public KeyCoord(double row, double colStart, double colEnd)
        {
            Row = row;
            ColStart = colStart;
            ColEnd = colEnd;
        }

        public double CenterCol
        {
            get { return (ColStart + ColEnd) * 0.5; }
        }
    }

    public static class KeyboardLayout
    {
        // Standard Win32 Virtual-Key Codes
        public const int VK_BACK = 0x08;
        public const int VK_TAB = 0x09;
        public const int VK_RETURN = 0x0D;
        public const int VK_SHIFT = 0x10;
        public const int VK_CONTROL = 0x11;
        public const int VK_MENU = 0x12;
        public const int VK_PAUSE = 0x13;
        public const int VK_CAPITAL = 0x14;
        public const int VK_ESCAPE = 0x1B;
        public const int VK_SPACE = 0x20;
        public const int VK_PRIOR = 0x21;
        public const int VK_NEXT = 0x22;
        public const int VK_END = 0x23;
        public const int VK_HOME = 0x24;
        public const int VK_LEFT = 0x25;
        public const int VK_UP = 0x26;
        public const int VK_RIGHT = 0x27;
        public const int VK_DOWN = 0x28;
        public const int VK_INSERT = 0x2D;
        public const int VK_DELETE = 0x2E;

        public const int VK_LWIN = 0x5B;
        public const int VK_RWIN = 0x5C;
        public const int VK_APPS = 0x5D;

        public const int VK_LSHIFT = 0xA0;
        public const int VK_RSHIFT = 0xA1;
        public const int VK_LCONTROL = 0xA2;
        public const int VK_RCONTROL = 0xA3;
        public const int VK_LMENU = 0xA4;
        public const int VK_RMENU = 0xA5;

        public const int VK_OEM_1 = 0xBA;      // ;:
        public const int VK_OEM_PLUS = 0xBB;   // =+
        public const int VK_OEM_COMMA = 0xBC;  // ,<
        public const int VK_OEM_MINUS = 0xBD;  // -_
        public const int VK_OEM_PERIOD = 0xBE; // .>
        public const int VK_OEM_2 = 0xBF;      // /?
        public const int VK_OEM_3 = 0xC0;      // `~
        public const int VK_OEM_4 = 0xDB;      // [{
        public const int VK_OEM_5 = 0xDC;      // \|
        public const int VK_OEM_6 = 0xDD;      // ]}
        public const int VK_OEM_7 = 0xDE;      // '"

        private static readonly Dictionary<int, KeyCoord> Coordinates = BuildCoordinates();

        private static Dictionary<int, KeyCoord> BuildCoordinates()
        {
            Dictionary<int, KeyCoord> map = new Dictionary<int, KeyCoord>();

            // Row -1: Esc & Function row
            map[VK_ESCAPE] = new KeyCoord(-1.0, 0.0);
            for (int i = 0; i < 12; i++)
            {
                // F1 (0x70) .. F12 (0x7B)
                map[0x70 + i] = new KeyCoord(-1.0, 1.4 + i * 1.05);
            }

            // Row 0: Number row (` 1 2 3 4 5 6 7 8 9 0 - = Backspace)
            map[VK_OEM_3] = new KeyCoord(0.0, 0.0);
            map['1'] = new KeyCoord(0.0, 1.0);
            map['2'] = new KeyCoord(0.0, 2.0);
            map['3'] = new KeyCoord(0.0, 3.0);
            map['4'] = new KeyCoord(0.0, 4.0);
            map['5'] = new KeyCoord(0.0, 5.0);
            map['6'] = new KeyCoord(0.0, 6.0);
            map['7'] = new KeyCoord(0.0, 7.0);
            map['8'] = new KeyCoord(0.0, 8.0);
            map['9'] = new KeyCoord(0.0, 9.0);
            map['0'] = new KeyCoord(0.0, 10.0);
            map[VK_OEM_MINUS] = new KeyCoord(0.0, 11.0);
            map[VK_OEM_PLUS] = new KeyCoord(0.0, 12.0);
            map[VK_BACK] = new KeyCoord(0.0, 13.0, 14.0);

            // Row 1: QWERTY row
            map[VK_TAB] = new KeyCoord(1.0, 0.0, 0.5);
            map['Q'] = new KeyCoord(1.0, 1.3);
            map['W'] = new KeyCoord(1.0, 2.3);
            map['E'] = new KeyCoord(1.0, 3.3);
            map['R'] = new KeyCoord(1.0, 4.3);
            map['T'] = new KeyCoord(1.0, 5.3);
            map['Y'] = new KeyCoord(1.0, 6.3);
            map['U'] = new KeyCoord(1.0, 7.3);
            map['I'] = new KeyCoord(1.0, 8.3);
            map['O'] = new KeyCoord(1.0, 9.3);
            map['P'] = new KeyCoord(1.0, 10.3);
            map[VK_OEM_4] = new KeyCoord(1.0, 11.3);
            map[VK_OEM_6] = new KeyCoord(1.0, 12.3);
            map[VK_OEM_5] = new KeyCoord(1.0, 13.3, 14.0);

            // Row 2: ASDF row
            map[VK_CAPITAL] = new KeyCoord(2.0, 0.0, 0.7);
            map['A'] = new KeyCoord(2.0, 1.6);
            map['S'] = new KeyCoord(2.0, 2.6);
            map['D'] = new KeyCoord(2.0, 3.6);
            map['F'] = new KeyCoord(2.0, 4.6);
            map['G'] = new KeyCoord(2.0, 5.6);
            map['H'] = new KeyCoord(2.0, 6.6);
            map['J'] = new KeyCoord(2.0, 7.6);
            map['K'] = new KeyCoord(2.0, 8.6);
            map['L'] = new KeyCoord(2.0, 9.6);
            map[VK_OEM_1] = new KeyCoord(2.0, 10.6);
            map[VK_OEM_7] = new KeyCoord(2.0, 11.6);
            map[VK_RETURN] = new KeyCoord(2.0, 12.6, 14.0);

            // Row 3: ZXCV row
            map['Z'] = new KeyCoord(3.0, 2.1);
            map['X'] = new KeyCoord(3.0, 3.1);
            map['C'] = new KeyCoord(3.0, 4.1);
            map['V'] = new KeyCoord(3.0, 5.1);
            map['B'] = new KeyCoord(3.0, 6.1);
            map['N'] = new KeyCoord(3.0, 7.1);
            map['M'] = new KeyCoord(3.0, 8.1);
            map[VK_OEM_COMMA] = new KeyCoord(3.0, 9.1);
            map[VK_OEM_PERIOD] = new KeyCoord(3.0, 10.1);
            map[VK_OEM_2] = new KeyCoord(3.0, 11.1);

            // Row 4: Spacebar spans under X..M/,
            map[VK_SPACE] = new KeyCoord(4.0, 3.6, 8.8);
            map[VK_APPS] = new KeyCoord(4.0, 11.5);

            // Navigation cluster
            map[VK_INSERT] = new KeyCoord(0.0, 15.2);
            map[VK_HOME] = new KeyCoord(0.0, 16.2);
            map[VK_PRIOR] = new KeyCoord(0.0, 17.2);
            map[VK_DELETE] = new KeyCoord(1.0, 15.2);
            map[VK_END] = new KeyCoord(1.0, 16.2);
            map[VK_NEXT] = new KeyCoord(1.0, 17.2);

            // Arrow cluster
            map[VK_UP] = new KeyCoord(3.0, 16.2);
            map[VK_LEFT] = new KeyCoord(4.0, 15.2);
            map[VK_DOWN] = new KeyCoord(4.0, 16.2);
            map[VK_RIGHT] = new KeyCoord(4.0, 17.2);

            // Numpad cluster (VK_NUMPAD0 = 0x60 .. VK_NUMPAD9 = 0x69)
            map[0x67] = new KeyCoord(1.0, 18.8); // 7
            map[0x68] = new KeyCoord(1.0, 19.8); // 8
            map[0x69] = new KeyCoord(1.0, 20.8); // 9
            map[0x64] = new KeyCoord(2.0, 18.8); // 4
            map[0x65] = new KeyCoord(2.0, 19.8); // 5
            map[0x66] = new KeyCoord(2.0, 20.8); // 6
            map[0x61] = new KeyCoord(3.0, 18.8); // 1
            map[0x62] = new KeyCoord(3.0, 19.8); // 2
            map[0x63] = new KeyCoord(3.0, 20.8); // 3
            map[0x60] = new KeyCoord(4.0, 18.8, 19.8); // 0
            map[0x6E] = new KeyCoord(4.0, 20.8); // Decimal
            map[0x6B] = new KeyCoord(1.5, 21.8); // Add
            map[0x6D] = new KeyCoord(0.0, 21.8); // Subtract
            map[0x6A] = new KeyCoord(0.0, 20.8); // Multiply
            map[0x6F] = new KeyCoord(0.0, 19.8); // Divide

            return map;
        }

        public static bool IsModifierKey(int vkCode)
        {
            return vkCode == VK_SHIFT
                || vkCode == VK_LSHIFT
                || vkCode == VK_RSHIFT
                || vkCode == VK_CONTROL
                || vkCode == VK_LCONTROL
                || vkCode == VK_RCONTROL
                || vkCode == VK_MENU
                || vkCode == VK_LMENU
                || vkCode == VK_RMENU
                || vkCode == VK_LWIN
                || vkCode == VK_RWIN;
        }

        public static bool IsCommandModifierKey(int vkCode)
        {
            return vkCode == VK_CONTROL
                || vkCode == VK_LCONTROL
                || vkCode == VK_RCONTROL
                || vkCode == VK_MENU
                || vkCode == VK_LMENU
                || vkCode == VK_RMENU
                || vkCode == VK_LWIN
                || vkCode == VK_RWIN;
        }

        public static bool TryGetCoord(int vkCode, out KeyCoord coord)
        {
            return Coordinates.TryGetValue(vkCode, out coord);
        }

        public static double Distance(KeyCoord a, KeyCoord b)
        {
            double dy = a.Row - b.Row;
            double dx;
            if (a.ColEnd < b.ColStart)
            {
                dx = b.ColStart - a.ColEnd;
            }
            else if (b.ColEnd < a.ColStart)
            {
                dx = a.ColStart - b.ColEnd;
            }
            else
            {
                dx = 0.0;
            }

            return Math.Sqrt(dx * dx + dy * dy);
        }

        public static bool ArePhysicallyAdjacent(int vkA, int vkB, double maxDistance)
        {
            if (vkA == vkB)
            {
                return true;
            }

            KeyCoord a;
            KeyCoord b;
            if (!Coordinates.TryGetValue(vkA, out a) || !Coordinates.TryGetValue(vkB, out b))
            {
                return false;
            }

            return Distance(a, b) <= maxDistance;
        }

        public static bool TryGetPassphraseChar(int vkCode, out char ch)
        {
            if (vkCode >= 'A' && vkCode <= 'Z')
            {
                ch = (char)(vkCode + 32);
                return true;
            }
            if (vkCode >= '0' && vkCode <= '9')
            {
                ch = (char)vkCode;
                return true;
            }
            if (vkCode >= 0x60 && vkCode <= 0x69)
            {
                ch = (char)('0' + (vkCode - 0x60));
                return true;
            }
            ch = '\0';
            return false;
        }

        public static string FormatKeyName(int vkCode)
        {
            if (vkCode >= 'A' && vkCode <= 'Z')
            {
                return ((char)vkCode).ToString();
            }
            if (vkCode >= '0' && vkCode <= '9')
            {
                return ((char)vkCode).ToString();
            }
            if (vkCode >= 0x70 && vkCode <= 0x7B)
            {
                return string.Format("F{0}", vkCode - 0x6F);
            }

            switch (vkCode)
            {
                case VK_SPACE: return "Space";
                case VK_RETURN: return "Enter";
                case VK_TAB: return "Tab";
                case VK_BACK: return "Backspace";
                case VK_ESCAPE: return "Esc";
                case VK_INSERT: return "Ins";
                case VK_DELETE: return "Del";
                case VK_HOME: return "Home";
                case VK_END: return "End";
                case VK_PRIOR: return "PgUp";
                case VK_NEXT: return "PgDn";
                case VK_UP: return "Up";
                case VK_DOWN: return "Down";
                case VK_LEFT: return "Left";
                case VK_RIGHT: return "Right";
                case VK_OEM_MINUS: return "-";
                case VK_OEM_PLUS: return "=";
                case VK_OEM_4: return "[";
                case VK_OEM_6: return "]";
                case VK_OEM_1: return ";";
                case VK_OEM_7: return "'";
                case VK_OEM_COMMA: return ",";
                case VK_OEM_PERIOD: return ".";
                case VK_OEM_2: return "/";
                case VK_OEM_3: return "`";
                case VK_OEM_5: return "\\";
                default: return string.Format("Key({0:X2})", vkCode);
            }
        }
    }
}
