using VoiceTyper.Core.Abstractions;

namespace VoiceTyper.Infrastructure.PostProcessing;

/// <summary>Used when post-processing is disabled.</summary>
public sealed class PassThroughPostProcessor : ITextPostProcessor
{
    public Task<string> ProcessAsync(string text, CancellationToken cancellationToken = default) => Task.FromResult(text);
}
