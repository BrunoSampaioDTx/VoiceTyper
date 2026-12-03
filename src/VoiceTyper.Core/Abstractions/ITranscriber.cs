namespace VoiceTyper.Core.Abstractions;

public interface ITranscriber
{
    /// <summary>Loads the model (downloading it first if needed).</summary>
    /// <param name="downloadProgress">Receives the download fraction (0..1) while the model is fetched.</param>
    Task InitializeAsync(IProgress<double>? downloadProgress = null, CancellationToken cancellationToken = default);

    /// <param name="samples">Mono float32 samples at <see cref="AudioFormat.SampleRate"/>.</param>
    Task<string> TranscribeAsync(float[] samples, CancellationToken cancellationToken = default);
}
