namespace VoiceTyper.Infrastructure.Transcription;

/// <summary>Resolves the local path of the speech model, fetching it if missing.</summary>
public interface IModelProvider
{
    Task<string> GetModelPathAsync(IProgress<double>? downloadProgress = null, CancellationToken cancellationToken = default);
}
