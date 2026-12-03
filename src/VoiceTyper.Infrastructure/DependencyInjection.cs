using Anthropic;
using Microsoft.Extensions.DependencyInjection;
using VoiceTyper.Core.Abstractions;
using VoiceTyper.Core.Options;
using VoiceTyper.Infrastructure.Audio;
using VoiceTyper.Infrastructure.Input;
using VoiceTyper.Infrastructure.Output;
using VoiceTyper.Infrastructure.PostProcessing;
using VoiceTyper.Infrastructure.Transcription;

namespace VoiceTyper.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddVoiceTyperInfrastructure(this IServiceCollection services, VoiceTyperOptions options)
    {
        services.AddSingleton<IAudioRecorder, MicrophoneRecorder>();
        services.AddSingleton<IAudioRecorder, SystemAudioRecorder>();
        services.AddSingleton<IHotkeyListener, LowLevelKeyboardHotkeyListener>();
        services.AddSingleton<ITextOutput, ClipboardPasteOutput>();
        services.AddSingleton<IModelProvider>(sp => ActivatorUtilities.CreateInstance<HttpModelProvider>(sp, new HttpClient()));
        services.AddSingleton<ITranscriber, TranscribeCppTranscriber>();

        if (options.PostProcessing is { Enabled: true, Provider: PostProcessingProvider.ClaudeCode })
        {
            services.AddSingleton<ITextPostProcessor, ClaudeCodePostProcessor>();
        }
        else if (options.PostProcessing.Enabled)
        {
            var apiKey = options.PostProcessing.ApiKey;
            services.AddSingleton(_ => apiKey.Length > 0
                ? new AnthropicClient { ApiKey = apiKey }
                : new AnthropicClient()); // falls back to ANTHROPIC_API_KEY
            services.AddSingleton<ITextPostProcessor, ClaudePostProcessor>();
        }
        else
        {
            services.AddSingleton<ITextPostProcessor, PassThroughPostProcessor>();
        }

        return services;
    }
}
