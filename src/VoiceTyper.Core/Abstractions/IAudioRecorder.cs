namespace VoiceTyper.Core.Abstractions;

/// <summary>Records audio from one source between Start and StopAsync.</summary>
public interface IAudioRecorder
{
    AudioSource Source { get; }

    /// <summary>Peak level (0..1) of each captured buffer while recording.</summary>
    event EventHandler<float>? LevelChanged;

    void Start();

    /// <summary>Stops recording and returns mono float32 samples at <see cref="AudioFormat.SampleRate"/>.</summary>
    Task<float[]> StopAsync();
}
