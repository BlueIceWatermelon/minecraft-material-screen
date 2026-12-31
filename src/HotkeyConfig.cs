namespace MaterialScreen
{
    /// <summary>Keyboard-only helpers for the global pin shortcut. Win32 modifier bits are used.</summary>
    public static class HotkeyConfig
    {
        public const int DefaultVirtualKey = 0xC0; // VK_OEM_3, the ` / ~ key
        public const int DefaultListUpKey = 0x26; // Up arrow
        public const int DefaultListDownKey = 0x28; // Down arrow
        public const int DefaultListCheckKey = 0x27; // Right arrow
        public const int DefaultListIgnoreKey = 0x25; // Left arrow
        public const uint AltModifier = 0x0001;
        public const uint ControlModifier = 0x0002;
        public const uint ShiftModifier = 0x0004;
        public const uint SupportedModifierMask = AltModifier | ControlModifier | ShiftModifier;

        public static uint NormalizeModifiers(int storedModifiers)
        {
            return ((uint)storedModifiers) & SupportedModifierMask;
        }

        public static int NormalizeVirtualKey(int storedVirtualKey)
        {
            return storedVirtualKey > 0 && storedVirtualKey <= 0xFE
                ? storedVirtualKey
                : DefaultVirtualKey;
        }

        public static int NormalizeListVirtualKey(int storedVirtualKey, int fallback)
        {
            return storedVirtualKey > 0 && storedVirtualKey <= 0xFE
                ? storedVirtualKey
                : fallback;
        }

        public static string Format(uint modifiers, int virtualKey)
        {
            return ModifierPrefix(modifiers) + GetKeyName(virtualKey);
        }

        public static string FormatListShortcut(uint modifiers, int virtualKey)
        {
            string prefix = ModifierPrefix(modifiers);
            switch (virtualKey)
            {
                case 0x25: return prefix + "←";
                case 0x26: return prefix + "↑";
                case 0x27: return prefix + "→";
                case 0x28: return prefix + "↓";
                default: return prefix + GetKeyName(virtualKey);
            }
        }

        private static string ModifierPrefix(uint modifiers)
        {
            string prefix = string.Empty;
            if ((modifiers & ControlModifier) != 0)
            {
                prefix += "Ctrl+";
            }

            if ((modifiers & AltModifier) != 0)
            {
                prefix += "Alt+";
            }

            if ((modifiers & ShiftModifier) != 0)
            {
                prefix += "Shift+";
            }

            return prefix;
        }

        public static string GetKeyName(int virtualKey)
        {
            if (virtualKey >= 0x41 && virtualKey <= 0x5A)
            {
                return ((char)virtualKey).ToString();
            }

            if (virtualKey >= 0x30 && virtualKey <= 0x39)
            {
                return ((char)virtualKey).ToString();
            }

            if (virtualKey >= 0x70 && virtualKey <= 0x87)
            {
                return "F" + (virtualKey - 0x6F);
            }

            if (virtualKey >= 0x60 && virtualKey <= 0x69)
            {
                return "Num" + (virtualKey - 0x60);
            }

            switch (virtualKey)
            {
                case 0xC0: return "`";
                case 0xBD: return "-";
                case 0xBB: return "=";
                case 0xDB: return "[";
                case 0xDD: return "]";
                case 0xDC: return "\\";
                case 0xBA: return ";";
                case 0xDE: return "'";
                case 0xBC: return ",";
                case 0xBE: return ".";
                case 0xBF: return "/";
                case 0x6A: return "Num*";
                case 0x6B: return "Num+";
                case 0x6D: return "Num-";
                case 0x6E: return "Num.";
                case 0x6F: return "Num/";
                case 0x20: return "Space";
                case 0x09: return "Tab";
                case 0x08: return "Backspace";
                case 0x0D: return "Enter";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0x24: return "Home";
                case 0x23: return "End";
                case 0x21: return "PageUp";
                case 0x22: return "PageDown";
                case 0x25: return "Left";
                case 0x26: return "Up";
                case 0x27: return "Right";
                case 0x28: return "Down";
                case 0x13: return "Pause";
                case 0x14: return "CapsLock";
                case 0x2C: return "PrintScreen";
                default: return "VK_" + virtualKey.ToString("X2");
            }
        }
    }
}
