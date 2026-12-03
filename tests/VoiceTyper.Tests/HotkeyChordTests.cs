using VoiceTyper.Core.Hotkeys;

namespace VoiceTyper.Tests;

public class HotkeyChordTests
{
    [Theory]
    [InlineData("Ctrl+Alt+Space", HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x20)]
    [InlineData("ctrl + shift + f9", HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, 0x78)]
    [InlineData("Win+S", HotkeyModifiers.Win, 'S')]
    [InlineData("F24", HotkeyModifiers.None, 0x87)]
    [InlineData("Alt+7", HotkeyModifiers.Alt, '7')]
    public void Parse_ValidChord_ReturnsModifiersAndKey(string text, HotkeyModifiers modifiers, int vk)
    {
        var chord = HotkeyChord.Parse(text);

        Assert.Equal(new HotkeyChord(modifiers, vk), chord);
    }

    [Theory]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+A+B")]
    [InlineData("Ctrl+Banana")]
    [InlineData("F25")]
    public void Parse_InvalidChord_Throws(string text)
    {
        Assert.Throws<FormatException>(() => HotkeyChord.Parse(text));
    }
}
