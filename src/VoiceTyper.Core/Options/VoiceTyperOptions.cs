namespace VoiceTyper.Core.Options;

public sealed class VoiceTyperOptions
{
    /// <summary>Language hint passed to the model (e.g. "pt"); empty for auto-detection.</summary>
    public string Language { get; set; } = "pt";

    /// <summary>GGUF model download URL (transcribe.cpp format).</summary>
    public string ModelUrl { get; set; } = ModelCatalog.Default.Url;

    public string MicrophoneHotkey { get; set; } = "Ctrl+Alt+Space";

    public string SystemAudioHotkey { get; set; } = "Ctrl+Alt+S";

    /// <summary>Recordings shorter than this are ignored (accidental taps).</summary>
    public int MinRecordingMs { get; set; } = 300;

    /// <summary>Terms the post-processor should spell correctly.</summary>
    public List<string> Vocabulary { get; set; } = ["Claude", "Claude Code", "VS Code", "PowerShell", "commit", "pull request", "endpoint"];

    public PostProcessingOptions PostProcessing { get; set; } = new();

    public HandsFreeOptions HandsFree { get; set; } = new();
}

/// <summary>Toggle dictation: press the shortcut once to start, again to stop (no key held).</summary>
public sealed class HandsFreeOptions
{
    public string Hotkey { get; set; } = "Ctrl+Alt+D";

    public AudioSource Source { get; set; } = AudioSource.Microphone;
}

public enum PostProcessingProvider
{
    /// <summary>Installed Claude Code CLI with its own login (e.g. a Claude Pro/Max subscription).</summary>
    ClaudeCode,

    /// <summary>Anthropic API (API key, ANTHROPIC_API_KEY or `ant auth login` profile; needs API credits).</summary>
    Api,
}

public sealed class PostProcessingOptions
{
    public bool Enabled { get; set; }

    public PostProcessingProvider Provider { get; set; } = PostProcessingProvider.ClaudeCode;

    public string Model { get; set; } = "claude-opus-5-5";

    /// <summary>Anthropic API key; empty falls back to the ANTHROPIC_API_KEY environment variable.</summary>
    public string ApiKey { get; set; } = string.Empty;
}
