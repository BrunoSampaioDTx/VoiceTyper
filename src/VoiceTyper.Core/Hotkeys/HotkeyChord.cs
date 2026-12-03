namespace VoiceTyper.Core.Hotkeys;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Ctrl = 1,
    Alt = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>A key combination such as "Ctrl+Alt+Space", with the key as a Windows virtual-key code.</summary>
public sealed record HotkeyChord(HotkeyModifiers Modifiers, int VirtualKey)
{
    private const int VkSpace = 0x20;
    private const int VkF1 = 0x70;

    public static HotkeyChord Parse(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        var modifiers = HotkeyModifiers.None;
        int? key = null;

        foreach (var raw in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var part = raw.ToUpperInvariant();
            switch (part)
            {
                case "CTRL" or "CONTROL": modifiers |= HotkeyModifiers.Ctrl; continue;
                case "ALT": modifiers |= HotkeyModifiers.Alt; continue;
                case "SHIFT": modifiers |= HotkeyModifiers.Shift; continue;
                case "WIN": modifiers |= HotkeyModifiers.Win; continue;
            }

            if (key is not null)
                throw new FormatException($"Hotkey '{text}' has more than one non-modifier key.");

            key = ParseKey(part) ?? throw new FormatException($"Unknown key '{raw}' in hotkey '{text}'.");
        }

        if (key is null)
            throw new FormatException($"Hotkey '{text}' has no key.");

        return new HotkeyChord(modifiers, key.Value);
    }

    private static int? ParseKey(string part)
    {
        if (part == "SPACE")
            return VkSpace;

        // Letters and digits map to their ASCII code.
        if (part.Length == 1 && char.IsAsciiLetterOrDigit(part[0]))
            return part[0];

        if (part.Length > 1 && part[0] == 'F' && int.TryParse(part.AsSpan(1), out var n) && n is >= 1 and <= 24)
            return VkF1 + n - 1;

        return null;
    }
}
