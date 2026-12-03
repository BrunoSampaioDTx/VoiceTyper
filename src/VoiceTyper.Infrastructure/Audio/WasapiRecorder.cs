using NAudio.CoreAudioApi;
using NAudio.Wave;
using VoiceTyper.Core;
using VoiceTyper.Core.Abstractions;

namespace VoiceTyper.Infrastructure.Audio;

/// <summary>Buffers a WASAPI capture in memory; a new capture is created per recording so the current default device is used.</summary>
public abstract class WasapiRecorder : IAudioRecorder
{
    private WasapiCapture? _capture;
    private MemoryStream? _buffer;
    private TaskCompletionSource<Exception?>? _stopped;

    public abstract AudioSource Source { get; }

    public event EventHandler<float>? LevelChanged;

    protected abstract WasapiCapture CreateCapture();

    public void Start()
    {
        if (_capture is not null)
            throw new InvalidOperationException("Recording already in progress.");

        var buffer = new MemoryStream();
        var stopped = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var capture = CreateCapture();

        var format = capture.WaveFormat;
        capture.DataAvailable += (_, e) =>
        {
            lock (buffer) buffer.Write(e.Buffer, 0, e.BytesRecorded);
            LevelChanged?.Invoke(this, AudioConverter.PeakLevel(e.Buffer.AsSpan(0, e.BytesRecorded), format));
        };
        capture.RecordingStopped += (_, e) => stopped.TrySetResult(e.Exception);
        capture.StartRecording();

        (_capture, _buffer, _stopped) = (capture, buffer, stopped);
    }

    public async Task<float[]> StopAsync()
    {
        var (capture, buffer, stopped) = (_capture, _buffer, _stopped);
        if (capture is null || buffer is null || stopped is null)
            throw new InvalidOperationException("No recording in progress.");

        (_capture, _buffer, _stopped) = (null, null, null);
        try
        {
            capture.StopRecording();
            var error = await stopped.Task;
            if (error is not null)
                throw error;

            byte[] data;
            lock (buffer) data = buffer.ToArray();
            return AudioConverter.ToMono16k(data, capture.WaveFormat);
        }
        finally
        {
            capture.Dispose();
            buffer.Dispose();
        }
    }
}

public sealed class MicrophoneRecorder : WasapiRecorder
{
    public override AudioSource Source => AudioSource.Microphone;

    protected override WasapiCapture CreateCapture() => new();
}

/// <summary>Records what the PC is playing (WASAPI loopback of the default output device).</summary>
public sealed class SystemAudioRecorder : WasapiRecorder
{
    public override AudioSource Source => AudioSource.SystemAudio;

    protected override WasapiCapture CreateCapture() => new WasapiLoopbackCapture();
}
