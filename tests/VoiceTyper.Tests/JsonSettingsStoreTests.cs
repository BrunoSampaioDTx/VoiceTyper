using VoiceTyper.Core.Options;
using VoiceTyper.Infrastructure.Settings;

namespace VoiceTyper.Tests;

public sealed class JsonSettingsStoreTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"voicetyper-{Guid.NewGuid():N}", "settings.json");

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var options = new JsonSettingsStore(_path).Load();

        Assert.Equal("pt", options.Language);
        Assert.Equal(ModelCatalog.Default.Url, options.ModelUrl);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsAndEncryptsApiKey()
    {
        var store = new JsonSettingsStore(_path);
        var options = new VoiceTyperOptions { Language = "en", MicrophoneHotkey = "Ctrl+F9" };
        options.PostProcessing.Enabled = true;
        options.PostProcessing.ApiKey = "sk-ant-secret";

        store.Save(options);
        var loaded = store.Load();

        Assert.Equal("en", loaded.Language);
        Assert.Equal("Ctrl+F9", loaded.MicrophoneHotkey);
        Assert.True(loaded.PostProcessing.Enabled);
        Assert.Equal("sk-ant-secret", loaded.PostProcessing.ApiKey);
        Assert.Equal("sk-ant-secret", options.PostProcessing.ApiKey); // caller's object is unchanged
        Assert.DoesNotContain("sk-ant-secret", File.ReadAllText(_path));
    }

    public void Dispose()
    {
        var dir = Path.GetDirectoryName(_path)!;
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }
}
