using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using VoiceTyper.Core.Abstractions;
using VoiceTyper.Core.Options;

namespace VoiceTyper.Infrastructure.Settings;

/// <summary>
/// Stores settings as JSON in %APPDATA%\VoiceTyper\settings.json.
/// The API key is encrypted with DPAPI (current Windows user only).
/// </summary>
public sealed class JsonSettingsStore(string? path = null) : ISettingsStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public string FilePath { get; } = path ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VoiceTyper", "settings.json");

    public VoiceTyperOptions Load()
    {
        if (!File.Exists(FilePath))
            return new VoiceTyperOptions();

        var options = JsonSerializer.Deserialize<VoiceTyperOptions>(File.ReadAllText(FilePath), Json) ?? new VoiceTyperOptions();
        options.PostProcessing.ApiKey = Unprotect(options.PostProcessing.ApiKey);
        return options;
    }

    public void Save(VoiceTyperOptions options)
    {
        var apiKey = options.PostProcessing.ApiKey;
        options.PostProcessing.ApiKey = Protect(apiKey);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(options, Json));
        }
        finally
        {
            options.PostProcessing.ApiKey = apiKey;
        }
    }

    private static string Protect(string value) => value.Length == 0
        ? value
        : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser));

    private static string Unprotect(string value)
    {
        if (value.Length == 0)
            return value;

        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return string.Empty; // encrypted by another user/machine: ask for the key again
        }
    }
}
