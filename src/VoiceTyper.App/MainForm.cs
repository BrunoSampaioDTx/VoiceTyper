using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace VoiceTyper.App;

/// <summary>
/// Main window: hosts the HTML UI (embedded wwwroot) in WebView2 and relays JSON messages.
/// Closing hides it to the tray.
/// </summary>
internal sealed class MainForm : Form
{
    private const string Origin = "https://voicetyper.local/";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };

    public MainForm()
    {
        Text = "VoiceTyper";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); // the app icon embedded in the exe

        var background = IsLightTheme() ? Color.FromArgb(0xF6, 0xF7, 0xF9) : Color.FromArgb(0x17, 0x18, 0x1B);
        BackColor = background;
        _web.DefaultBackgroundColor = background; // no white flash while the page loads
        Controls.Add(_web);
        Load += async (_, _) =>
        {
            // Sizes are CSS pixels scaled to the window DPI (known only once the handle exists);
            // the height is refitted when the page reports its content height.
            ClientSize = new Size(ToDevice(900), ToDevice(700));
            CenterToScreen();
            await InitializeWebViewAsync();
        };
    }

    /// <summary>Raised with each message posted by the page.</summary>
    public event EventHandler<JsonElement>? MessageReceived;

    /// <summary>Sets the client height to the page's content height (CSS pixels), keeping the window centered.</summary>
    public void FitContentHeight(double cssHeight)
    {
        var chrome = Height - ClientSize.Height;
        var maxHeight = Screen.FromControl(this).WorkingArea.Height - chrome;
        var height = Math.Min(ToDevice(cssHeight), maxHeight);
        var center = new Point(Left + Width / 2, Top + Height / 2);
        ClientSize = new Size(ClientSize.Width, height);
        Location = new Point(center.X - Width / 2, center.Y - Height / 2);
    }

    private int ToDevice(double cssPixels) => (int)Math.Ceiling(cssPixels * DeviceDpi / 96.0);

    public void Post(object message)
    {
        if (_web.CoreWebView2 is not null)
            _web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message, Json));
    }

    private async Task InitializeWebViewAsync()
    {
        var dataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VoiceTyper", "WebView2");
        var environment = await CoreWebView2Environment.CreateAsync(null, dataFolder);
        await _web.EnsureCoreWebView2Async(environment);

        var core = _web.CoreWebView2!;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsZoomControlEnabled = false;
#if !DEBUG
        core.Settings.AreDevToolsEnabled = false;
#endif
        core.AddWebResourceRequestedFilter(Origin + "*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += (_, e) => e.Response = ServeEmbedded(environment, new Uri(e.Request.Uri).AbsolutePath.TrimStart('/'));
        core.WebMessageReceived += (_, e) =>
        {
            using var document = JsonDocument.Parse(e.WebMessageAsJson);
            MessageReceived?.Invoke(this, document.RootElement.Clone());
        };
        core.Navigate(Origin + "index.html");
    }

    private static CoreWebView2WebResourceResponse ServeEmbedded(CoreWebView2Environment environment, string path)
    {
        var stream = typeof(MainForm).Assembly.GetManifestResourceStream("wwwroot/" + path);
        if (stream is null)
            return environment.CreateWebResourceResponse(null, 404, "Not Found", string.Empty);

        var contentType = Path.GetExtension(path) switch
        {
            ".html" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" => "text/javascript; charset=utf-8",
            _ => "application/octet-stream",
        };
        return environment.CreateWebResourceResponse(stream, 200, "OK", $"Content-Type: {contentType}");
    }

    private static bool IsLightTheme() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is int value
        && value != 0;

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Closing the window keeps the app running in the tray; Exit is in the tray menu.
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnFormClosing(e);
    }
}
