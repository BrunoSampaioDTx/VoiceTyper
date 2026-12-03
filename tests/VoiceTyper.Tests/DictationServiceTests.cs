using Microsoft.Extensions.Logging.Abstractions;
using VoiceTyper.Core;
using VoiceTyper.Core.Abstractions;
using VoiceTyper.Core.Options;
using VoiceTyper.Core.Services;

namespace VoiceTyper.Tests;

public class DictationServiceTests
{
    private const int OneSecond = AudioFormat.SampleRate;

    private readonly FakeRecorder _mic = new(AudioSource.Microphone);
    private readonly FakeRecorder _system = new(AudioSource.SystemAudio);
    private readonly FakeTranscriber _transcriber = new();
    private readonly FakeOutput _output = new();

    [Fact]
    public async Task PressAndRelease_TranscribesPostProcessesAndOutputs()
    {
        var service = await StartedServiceAsync(new UpperCasePostProcessor());
        string? delivered = null;
        service.TextDelivered += (_, text) => delivered = text;

        service.HandlePressed(AudioSource.Microphone);
        await service.HandleReleasedAsync(AudioSource.Microphone);

        Assert.Equal(["OLÁ MUNDO"], _output.Written);
        Assert.Equal("OLÁ MUNDO", delivered);
        Assert.Equal(DictationState.Idle, service.State);
    }

    [Fact]
    public async Task Toggle_FirstStartsSecondStopsAndOutputs()
    {
        var service = await StartedServiceAsync();

        await service.ToggleAsync(AudioSource.Microphone);
        Assert.True(_mic.Started);
        Assert.Equal(DictationState.Recording, service.State);
        Assert.Empty(_output.Written);

        await service.ToggleAsync(AudioSource.Microphone);
        Assert.Equal(["olá mundo"], _output.Written);
        Assert.Equal(DictationState.Idle, service.State);
    }

    [Fact]
    public async Task Toggle_WhileHoldRecordingOtherSource_IsIgnored()
    {
        var service = await StartedServiceAsync();

        service.HandlePressed(AudioSource.Microphone);
        await service.ToggleAsync(AudioSource.SystemAudio);

        Assert.False(_system.Started);
        Assert.Equal(DictationState.Recording, service.State);
    }

    [Fact]
    public async Task ShortRecording_IsIgnored()
    {
        _mic.Samples = new float[OneSecond / 10]; // 100 ms < 300 ms minimum
        var service = await StartedServiceAsync();

        service.HandlePressed(AudioSource.Microphone);
        await service.HandleReleasedAsync(AudioSource.Microphone);

        Assert.Equal(0, _transcriber.Calls);
        Assert.Empty(_output.Written);
    }

    [Fact]
    public async Task SecondSourceWhileRecording_IsIgnored()
    {
        var service = await StartedServiceAsync();

        service.HandlePressed(AudioSource.Microphone);
        service.HandlePressed(AudioSource.SystemAudio);
        await service.HandleReleasedAsync(AudioSource.SystemAudio);
        await service.HandleReleasedAsync(AudioSource.Microphone);

        Assert.False(_system.Started);
        Assert.Single(_output.Written);
    }

    [Fact]
    public void PressBeforeModelLoaded_IsIgnored()
    {
        var service = CreateService(new PassThrough());

        service.HandlePressed(AudioSource.Microphone);

        Assert.False(_mic.Started);
    }

    [Fact]
    public async Task TranscriptionFailure_RaisesFailedAndReturnsToIdle()
    {
        _transcriber.Error = new InvalidOperationException("boom");
        var service = await StartedServiceAsync();
        Exception? failure = null;
        service.Failed += (_, ex) => failure = ex;

        service.HandlePressed(AudioSource.Microphone);
        await service.HandleReleasedAsync(AudioSource.Microphone);

        Assert.Same(_transcriber.Error, failure);
        Assert.Equal(DictationState.Idle, service.State);
        Assert.Empty(_output.Written);
    }

    private async Task<DictationService> StartedServiceAsync(ITextPostProcessor? postProcessor = null)
    {
        var service = CreateService(postProcessor ?? new PassThrough());
        await service.StartAsync();
        return service;
    }

    private DictationService CreateService(ITextPostProcessor postProcessor) => new(
        new FakeHotkeys(),
        [_mic, _system],
        _transcriber,
        postProcessor,
        _output,
        Microsoft.Extensions.Options.Options.Create(new VoiceTyperOptions()),
        NullLogger<DictationService>.Instance);

    private sealed class FakeRecorder(AudioSource source) : IAudioRecorder
    {
        public AudioSource Source => source;
        public event EventHandler<float>? LevelChanged { add { } remove { } }
        public float[] Samples { get; set; } = new float[OneSecond];
        public bool Started { get; private set; }

        public void Start() => Started = true;

        public Task<float[]> StopAsync() => Task.FromResult(Samples);
    }

    private sealed class FakeTranscriber : ITranscriber
    {
        public int Calls { get; private set; }
        public Exception? Error { get; set; }

        public Task InitializeAsync(IProgress<double>? downloadProgress = null, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<string> TranscribeAsync(float[] samples, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Error is null ? Task.FromResult("olá mundo") : Task.FromException<string>(Error);
        }
    }

    private sealed class FakeOutput : ITextOutput
    {
        public List<string> Written { get; } = [];

        public Task WriteAsync(string text, CancellationToken cancellationToken = default)
        {
            Written.Add(text);
            return Task.CompletedTask;
        }
    }

    private sealed class PassThrough : ITextPostProcessor
    {
        public Task<string> ProcessAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult(text);
    }

    private sealed class UpperCasePostProcessor : ITextPostProcessor
    {
        public Task<string> ProcessAsync(string text, CancellationToken cancellationToken = default) =>
            Task.FromResult(text.ToUpperInvariant());
    }

    private sealed class FakeHotkeys : IHotkeyListener
    {
        public event EventHandler<AudioSource>? Pressed { add { } remove { } }
        public event EventHandler<AudioSource>? Released { add { } remove { } }
        public event EventHandler<AudioSource>? Toggled { add { } remove { } }

        public void Start() { }

        public void Dispose() { }
    }
}
