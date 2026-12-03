using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Options;
using VoiceTyper.Core;
using VoiceTyper.Core.Abstractions;
using VoiceTyper.Core.Hotkeys;
using VoiceTyper.Core.Options;
using VoiceTyper.Core.Services;
using VoiceTyper.Infrastructure.Transcription;

namespace VoiceTyper.App;

/// <summary>
/// Composes the UI: tray icon, main window (HTML UI) and recording overlay,
/// and bridges them to <see cref="DictationService"/> and the settings store.
/// </summary>
internal sealed class TrayApplicationContext : ApplicationContext
{
    private readonly DictationService _dictation;
    private readonly ISettingsStore _settings;
    private readonly VoiceTyperOptions _options;
    private readonly MainForm _window = new();
    private readonly RecordingOverlay _overlay = new();
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _status;
    private readonly ToolStripMenuItem _toggleItem;
    private readonly WindowsFormsSynchronizationContext _ui = new();
    private readonly Dictionary<DictationState, Icon> _icons =
        Enum.GetValues<DictationState>().ToDictionary(s => s, s => TrayIcons.Circle(TrayIcons.Describe(s).Color));

    private DictationState _state = DictationState.Loading;
    private string? _lastText;
    private string? _lastError;

    public TrayApplicationContext(DictationService dictation, ISettingsStore settings, IOptions<VoiceTyperOptions> options)
    {
        _dictation = dictation;
        _settings = settings;
        _options = options.Value;

        _status = new ToolStripMenuItem { Enabled = false };
        var menu = new ContextMenuStrip();
        menu.Items.Add(_status);
        menu.Items.Add(new ToolStripSeparator());
        _toggleItem = new ToolStripMenuItem("Start hands-free dictation", null, (_, _) => _ = _dictation.ToggleAsync(_options.HandsFree.Source));
        menu.Items.Add(_toggleItem);
        menu.Items.Add("Open VoiceTyper", null, (_, _) => ShowWindow());
        menu.Items.Add("Exit", null, (_, _) => ExitThread());

        _tray = new NotifyIcon { ContextMenuStrip = menu, Visible = true };
        _tray.DoubleClick += (_, _) => ShowWindow();

        _window.MessageReceived += (_, message) => HandleUiMessage(message);
        _dictation.StateChanged += (_, state) => _ui.Post(_ => ShowState(state), null);
        _dictation.AudioLevel += (_, level) => _overlay.SetLevel(level);
        _dictation.Failed += (_, ex) => _ui.Post(_ => ShowError(ex.Message), null);
        _dictation.TextDelivered += (_, text) => _ui.Post(_ =>
        {
            _lastText = text;
            _window.Post(new { type = "text", text });
        }, null);
        _dictation.DownloadProgress += (_, value) => _ui.Post(_ => _window.Post(new { type = "progress", value }), null);

        ShowState(DictationState.Loading);
        ShowWindow();
        _ = StartAsync();
    }

    private async Task StartAsync()
    {
        try
        {
            await _dictation.StartAsync(); // hook installs synchronously on this (UI) thread
        }
        catch (Exception ex)
        {
            ShowError($"Startup failed: {ex.Message}");
        }
    }

    private void HandleUiMessage(JsonElement message)
    {
        switch (message.GetProperty("type").GetString())
        {
            case "ready":
                _window.Post(new
                {
                    type = "init",
                    settings = _options,
                    models = ModelCatalog.Models.Select(m => new { m.Name, m.Url, Downloaded = IsDownloaded(m.Url) }),
                    state = StateName(_state),
                    lastText = _lastText,
                    error = _lastError,
                    version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3),
                });
                break;
            case "save":
                Save(message.GetProperty("settings").Deserialize<VoiceTyperOptions>(App.MainForm.Json)!);
                break;
            case "toggle":
                _ = _dictation.ToggleAsync(_options.HandsFree.Source);
                break;
            case "fit":
                _window.FitContentHeight(message.GetProperty("height").GetDouble());
                break;
            case "copy":
                Clipboard.SetText(message.GetProperty("text").GetString()!);
                break;
            case "openModelsFolder":
                Directory.CreateDirectory(HttpModelProvider.ModelsDirectory);
                Process.Start(new ProcessStartInfo(HttpModelProvider.ModelsDirectory) { UseShellExecute = true });
                break;
        }
    }

    private void Save(VoiceTyperOptions settings)
    {
        try
        {
            HotkeyChord[] chords =
            [
                HotkeyChord.Parse(settings.MicrophoneHotkey),
                HotkeyChord.Parse(settings.SystemAudioHotkey),
                HotkeyChord.Parse(settings.HandsFree.Hotkey),
            ];
            if (chords.Distinct().Count() != chords.Length)
                throw new FormatException("Each shortcut must be different.");
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            _window.Post(new { type = "saveError", message = ex.Message });
            return;
        }

        _settings.Save(settings);
        Application.Restart(); // hotkeys, model and cleanup are wired at startup
    }

    private void ShowWindow()
    {
        _window.Show();
        if (_window.WindowState == FormWindowState.Minimized)
            _window.WindowState = FormWindowState.Normal;
        _window.Activate();
    }

    private void ShowState(DictationState state)
    {
        _state = state;
        var text = TrayIcons.Describe(state).Text;
        _tray.Icon = _icons[state];
        _tray.Text = $"VoiceTyper - {text}";
        _status.Text = text;
        _toggleItem.Text = state == DictationState.Recording ? "Stop dictation and transcribe" : "Start hands-free dictation";
        _toggleItem.Enabled = state is DictationState.Idle or DictationState.Recording;
        _window.Post(new { type = "state", state = StateName(state) });

        switch (state)
        {
            case DictationState.Recording: _overlay.ShowRecording(); break;
            case DictationState.Transcribing: _overlay.ShowTranscribing(); break;
            default: _overlay.HideOverlay(); break;
        }
    }

    private void ShowError(string message)
    {
        _lastError = message;
        _window.Post(new { type = "error", message });
        _tray.ShowBalloonTip(5000, "VoiceTyper", message, ToolTipIcon.Error);
    }

    private static string StateName(DictationState state) => state.ToString().ToLowerInvariant();

    private static bool IsDownloaded(string url) =>
        File.Exists(Path.Combine(HttpModelProvider.ModelsDirectory, Path.GetFileName(new Uri(url).LocalPath)));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tray.Visible = false;
            _tray.Dispose();
            _overlay.Dispose();
            _window.Dispose();
            _dictation.Dispose();
            foreach (var icon in _icons.Values)
                icon.Dispose();
        }

        base.Dispose(disposing);
    }
}
