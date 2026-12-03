using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceTyper.Core.Abstractions;
using VoiceTyper.Core.Options;

namespace VoiceTyper.Core.Services;

/// <summary>
/// Push-to-talk pipeline: hotkey down starts recording, hotkey up stops it,
/// then transcribe -> post-process -> output. One dictation at a time.
/// </summary>
public sealed class DictationService : IDisposable
{
    private readonly IHotkeyListener _hotkeys;
    private readonly IReadOnlyDictionary<AudioSource, IAudioRecorder> _recorders;
    private readonly ITranscriber _transcriber;
    private readonly ITextPostProcessor _postProcessor;
    private readonly ITextOutput _output;
    private readonly VoiceTyperOptions _options;
    private readonly ILogger<DictationService> _logger;

    private readonly Lock _gate = new();
    private IAudioRecorder? _active;
    private bool _ready;
    private bool _busy;

    public DictationService(
        IHotkeyListener hotkeys,
        IEnumerable<IAudioRecorder> recorders,
        ITranscriber transcriber,
        ITextPostProcessor postProcessor,
        ITextOutput output,
        IOptions<VoiceTyperOptions> options,
        ILogger<DictationService> logger)
    {
        _hotkeys = hotkeys;
        _recorders = recorders.ToDictionary(r => r.Source);
        foreach (var recorder in _recorders.Values)
            recorder.LevelChanged += (_, level) => AudioLevel?.Invoke(this, level);
        _transcriber = transcriber;
        _postProcessor = postProcessor;
        _output = output;
        _options = options.Value;
        _logger = logger;
    }

    public DictationState State { get; private set; } = DictationState.Loading;

    public event EventHandler<DictationState>? StateChanged;

    public event EventHandler<Exception>? Failed;

    /// <summary>Raised with the final text after it was output.</summary>
    public event EventHandler<string>? TextDelivered;

    /// <summary>Peak level (0..1) of the active recording, raised from the capture thread.</summary>
    public event EventHandler<float>? AudioLevel;

    /// <summary>Raised with the model download fraction (0..1) while loading.</summary>
    public event EventHandler<double>? DownloadProgress;

    /// <summary>Starts listening for hotkeys and loads the model. Must be called on a thread with a message loop.</summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        _hotkeys.Pressed += (_, source) => HandlePressed(source);
        _hotkeys.Released += (_, source) => _ = HandleReleasedAsync(source);
        _hotkeys.Toggled += (_, source) => _ = ToggleAsync(source);
        _hotkeys.Start();

        SetState(DictationState.Loading);
        var progress = new Progress<double>(fraction => DownloadProgress?.Invoke(this, fraction));
        await _transcriber.InitializeAsync(progress, cancellationToken);
        lock (_gate) _ready = true;
        SetState(DictationState.Idle);
    }

    public void HandlePressed(AudioSource source)
    {
        lock (_gate)
        {
            if (!_ready || _busy || _active is not null)
                return;

            var recorder = _recorders[source];
            try
            {
                recorder.Start();
            }
            catch (Exception ex)
            {
                ReportFailure(ex);
                return;
            }

            _active = recorder;
        }

        SetState(DictationState.Recording);
    }

    public async Task HandleReleasedAsync(AudioSource source)
    {
        IAudioRecorder recorder;
        lock (_gate)
        {
            if (_active is null || _active.Source != source)
                return;

            recorder = _active;
            _active = null;
            _busy = true;
        }

        try
        {
            var samples = await recorder.StopAsync();
            var minSamples = (long)_options.MinRecordingMs * AudioFormat.SampleRate / 1000;
            if (samples.Length < minSamples)
            {
                _logger.LogDebug("Ignored {Source} recording of {Samples} samples", source, samples.Length);
                return;
            }

            SetState(DictationState.Transcribing);
            var text = await _transcriber.TranscribeAsync(samples);
            if (string.IsNullOrWhiteSpace(text))
                return;

            text = await _postProcessor.ProcessAsync(text);
            await _output.WriteAsync(text);
            TextDelivered?.Invoke(this, text);
        }
        catch (Exception ex)
        {
            ReportFailure(ex);
        }
        finally
        {
            lock (_gate) _busy = false;
            SetState(DictationState.Idle);
        }
    }

    /// <summary>Hands-free: starts recording from <paramref name="source"/>, or stops and transcribes if it is already recording.</summary>
    public Task ToggleAsync(AudioSource source)
    {
        bool recording;
        lock (_gate) recording = _active?.Source == source;

        if (recording)
            return HandleReleasedAsync(source);

        HandlePressed(source);
        return Task.CompletedTask;
    }

    public void Dispose() => _hotkeys.Dispose();

    private void SetState(DictationState state)
    {
        State = state;
        StateChanged?.Invoke(this, state);
    }

    private void ReportFailure(Exception ex)
    {
        _logger.LogError(ex, "Dictation failed");
        Failed?.Invoke(this, ex);
    }
}
