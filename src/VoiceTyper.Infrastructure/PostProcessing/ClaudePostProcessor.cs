using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta;
using Anthropic.Models.Beta.Messages;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceTyper.Core.Abstractions;
using VoiceTyper.Core.Options;

namespace VoiceTyper.Infrastructure.PostProcessing;

/// <summary>
/// Cleans a transcript with Claude (punctuation, pt-PT spelling, technical terms).
/// On any API failure the raw transcript is returned so a dictation is never lost.
/// </summary>
public sealed class ClaudePostProcessor(
    AnthropicClient client,
    IOptions<VoiceTyperOptions> options,
    ILogger<ClaudePostProcessor> logger) : ITextPostProcessor
{
    private readonly string _systemPrompt = CleanupPrompt.System(options.Value.Vocabulary);

    public async Task<string> ProcessAsync(string text, CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await client.Beta.Messages.Create(new MessageCreateParams
            {
                Model = options.Value.PostProcessing.Model,
                MaxTokens = 4096,
                System = _systemPrompt,
                Messages = [new BetaUserMessageParam { Content = CleanupPrompt.User(text) }],
                OutputConfig = new BetaOutputConfig { Effort = Effort.Low },
                Betas = [AnthropicBeta.ServerSideFallback2026_07_01],
                Fallbacks = new Default(),
            }, cancellationToken);

            if (response.StopReason == "refusal")
            {
                logger.LogWarning("Post-processing refused; using raw transcript");
                return text;
            }

            var cleaned = string.Concat(response.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(b => b.Text)).Trim();
            return cleaned.Length > 0 ? cleaned : text;
        }
        catch (AnthropicApiException ex)
        {
            logger.LogWarning(ex, "Post-processing failed; using raw transcript");
            return text;
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Post-processing unreachable; using raw transcript");
            return text;
        }
    }
}
