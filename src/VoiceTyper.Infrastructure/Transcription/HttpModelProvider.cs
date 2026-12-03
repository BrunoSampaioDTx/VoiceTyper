using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceTyper.Core.Options;

namespace VoiceTyper.Infrastructure.Transcription;

/// <summary>Keeps models in %LOCALAPPDATA%\VoiceTyper\models and downloads them on first use.</summary>
public sealed class HttpModelProvider(HttpClient http, IOptions<VoiceTyperOptions> options, ILogger<HttpModelProvider> logger)
    : IModelProvider
{
    public static string ModelsDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VoiceTyper", "models");

    public async Task<string> GetModelPathAsync(IProgress<double>? downloadProgress = null, CancellationToken cancellationToken = default)
    {
        var url = new Uri(options.Value.ModelUrl);
        var path = Path.Combine(ModelsDirectory, Path.GetFileName(url.LocalPath));
        if (File.Exists(path))
            return path;

        Directory.CreateDirectory(ModelsDirectory);
        var partial = path + ".part";
        logger.LogInformation("Downloading model {Url}", url);

        using (var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength;
            await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using var target = File.Create(partial);

            var buffer = new byte[1 << 20];
            long received = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                received += read;
                if (total > 0)
                    downloadProgress?.Report((double)received / total.Value);
            }
        }

        File.Move(partial, path, overwrite: true);
        return path;
    }
}
