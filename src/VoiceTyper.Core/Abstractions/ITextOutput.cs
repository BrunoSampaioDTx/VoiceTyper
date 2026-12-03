namespace VoiceTyper.Core.Abstractions;

/// <summary>Delivers the final text to the user (e.g. pastes it at the cursor).</summary>
public interface ITextOutput
{
    Task WriteAsync(string text, CancellationToken cancellationToken = default);
}
