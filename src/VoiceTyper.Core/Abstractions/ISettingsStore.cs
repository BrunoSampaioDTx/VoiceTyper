using VoiceTyper.Core.Options;

namespace VoiceTyper.Core.Abstractions;

/// <summary>Persists user settings; missing settings fall back to <see cref="VoiceTyperOptions"/> defaults.</summary>
public interface ISettingsStore
{
    VoiceTyperOptions Load();

    void Save(VoiceTyperOptions options);
}
