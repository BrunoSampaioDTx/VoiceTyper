using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace VoiceTyper.App;

/// <summary>
/// Small always-on-top pill at the bottom of the active screen: level meter and timer while recording,
/// animated dots while transcribing. Never takes focus and ignores the mouse, so pasting is not disturbed.
/// </summary>
internal sealed partial class RecordingOverlay : Form
{
    private const int BarCount = 18;

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 33 };
    private readonly Stopwatch _elapsed = new();
    private readonly float[] _bars = new float[BarCount];
    private volatile float _level;
    private bool _transcribing;

    public RecordingOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.FromArgb(24, 24, 27);
        DoubleBuffered = true;
        _timer.Tick += (_, _) => Tick();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WsExTopmost = 0x8, WsExTransparent = 0x20, WsExToolWindow = 0x80, WsExNoActivate = 0x08000000;
            var cp = base.CreateParams;
            cp.ExStyle |= WsExTopmost | WsExTransparent | WsExToolWindow | WsExNoActivate;
            return cp;
        }
    }

    /// <summary>Thread-safe: called from the capture thread.</summary>
    public void SetLevel(float level) => _level = level;

    public void ShowRecording()
    {
        _transcribing = false;
        Array.Clear(_bars);
        _level = 0;
        _elapsed.Restart();
        Present();
    }

    public void ShowTranscribing()
    {
        _transcribing = true;
        _elapsed.Restart();
        Present();
    }

    public void HideOverlay()
    {
        _timer.Stop();
        Hide();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        const int DwmwaWindowCornerPreference = 33, DwmwcpRound = 2;
        var preference = DwmwcpRound;
        DwmSetWindowAttribute(Handle, DwmwaWindowCornerPreference, ref preference, sizeof(int)); // Windows 11 rounded corners
    }

    private void Present()
    {
        var scale = DeviceDpi / 96f;
        var size = new Size((int)(_transcribing ? 190 * scale : 230 * scale), (int)(44 * scale));
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Bounds = new Rectangle(area.Left + (area.Width - size.Width) / 2, area.Bottom - size.Height - (int)(40 * scale), size.Width, size.Height);
        if (!Visible)
            Show();
        _timer.Start();
        Invalidate();
    }

    private void Tick()
    {
        if (!_transcribing)
        {
            Array.Copy(_bars, 1, _bars, 0, BarCount - 1);
            _bars[^1] = MathF.Min(1f, MathF.Sqrt(_level) * 1.2f); // sqrt makes quiet speech visible
        }

        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var scale = DeviceDpi / 96f;
        var h = ClientSize.Height;
        var x = 16 * scale;

        // Status dot: red pulsing while recording, amber while transcribing.
        var pulse = 0.55f + 0.45f * MathF.Abs(MathF.Sin(_elapsed.ElapsedMilliseconds / 400f));
        var dotColor = _transcribing ? Color.FromArgb(245, 158, 11) : Color.FromArgb((int)(255 * pulse), 229, 72, 77);
        var dot = 10 * scale;
        using (var brush = new SolidBrush(dotColor))
            g.FillEllipse(brush, x, (h - dot) / 2, dot, dot);
        x += dot + 12 * scale;

        using var font = new Font("Segoe UI", 10f, FontStyle.Regular);
        using var textBrush = new SolidBrush(Color.FromArgb(232, 233, 235));

        if (_transcribing)
        {
            var dots = new string('.', (int)(_elapsed.ElapsedMilliseconds / 350 % 4));
            DrawCentered(g, "Transcribing" + dots, font, textBrush, x, h);
            return;
        }

        // Level meter.
        var barWidth = 3 * scale;
        var gap = 3 * scale;
        var maxBar = h - 18 * scale;
        using (var barBrush = new SolidBrush(Color.FromArgb(232, 233, 235)))
        {
            foreach (var level in _bars)
            {
                var barHeight = MathF.Max(3 * scale, level * maxBar);
                using var path = RoundedBar(x, (h - barHeight) / 2, barWidth, barHeight);
                g.FillPath(barBrush, path);
                x += barWidth + gap;
            }
        }

        x += 8 * scale;
        var t = _elapsed.Elapsed;
        DrawCentered(g, $"{(int)t.TotalMinutes}:{t.Seconds:00}", font, textBrush, x, h);
    }

    private static void DrawCentered(Graphics g, string text, Font font, Brush brush, float x, int height)
    {
        var size = g.MeasureString(text, font);
        g.DrawString(text, font, brush, x, (height - size.Height) / 2);
    }

    private static GraphicsPath RoundedBar(float x, float y, float width, float height)
    {
        var path = new GraphicsPath();
        var r = width;
        path.AddArc(x, y, r, r, 180, 180);
        path.AddArc(x, y + height - r, r, r, 0, 180);
        path.CloseFigure();
        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _timer.Dispose();
        base.Dispose(disposing);
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
