using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using VoiceTyper.Core;

namespace VoiceTyper.App;

internal static partial class TrayIcons
{
    public static (Color Color, string Text) Describe(DictationState state) => state switch
    {
        DictationState.Loading => (Color.Gray, "Loading model..."),
        DictationState.Idle => (Color.SeaGreen, "Ready"),
        DictationState.Recording => (Color.Red, "Recording..."),
        DictationState.Transcribing => (Color.Orange, "Transcribing..."),
        _ => (Color.Gray, state.ToString()),
    };

    /// <summary>Draws a filled circle icon; the GDI handle is copied so it can be released immediately.</summary>
    public static Icon Circle(Color color)
    {
        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(color);
            g.FillEllipse(brush, 3, 3, 26, 26);
        }

        var handle = bitmap.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(handle);
            return (Icon)temp.Clone();
        }
        finally
        {
            DestroyIcon(handle);
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(IntPtr handle);
}
