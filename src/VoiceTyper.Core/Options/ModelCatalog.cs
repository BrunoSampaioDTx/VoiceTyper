namespace VoiceTyper.Core.Options;

public sealed record SpeechModel(string Name, string Url);

/// <summary>Speech models offered in the settings window (transcribe.cpp GGUF files on Hugging Face).</summary>
public static class ModelCatalog
{
    private const string Base = "https://huggingface.co/handy-computer";

    public static IReadOnlyList<SpeechModel> Models { get; } =
    [
        new("Parakeet Ultra Q8_0 (706 MB, recommended)", $"{Base}/parakeet-ultra-gguf/resolve/main/parakeet-ultra-Q8_0.gguf"),
        new("Parakeet Ultra Q4_K_M (464 MB, smaller)", $"{Base}/parakeet-ultra-gguf/resolve/main/parakeet-ultra-Q4_K_M.gguf"),
        new("Parakeet TDT 0.6B v3 Q8_0 (705 MB)", $"{Base}/parakeet-tdt-0.6b-v3-gguf/resolve/main/parakeet-tdt-0.6b-v3-Q8_0.gguf"),
        new("Whisper large-v3 turbo Q8_0 (845 MB)", $"{Base}/whisper-large-v3-turbo-gguf/resolve/main/whisper-large-v3-turbo-Q8_0.gguf"),
        new("Whisper large-v3 Q8_0 (1.6 GB)", $"{Base}/whisper-large-v3-gguf/resolve/main/whisper-large-v3-Q8_0.gguf"),
    ];

    public static SpeechModel Default => Models[0];
}
