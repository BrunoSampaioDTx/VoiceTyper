namespace VoiceTyper.Core.Abstractions;

/// <summary>Cleans up a raw transcript before it is output.</summary>
public interface ITextPostProcessor
{
    Task<string> ProcessAsync(string text, CancellationToken cancellationToken = default);
}
