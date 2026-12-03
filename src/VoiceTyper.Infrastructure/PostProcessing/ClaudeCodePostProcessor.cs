using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceTyper.Core.Abstractions;
using VoiceTyper.Core.Options;

namespace VoiceTyper.Infrastructure.PostProcessing;

/// <summary>
/// Cleans a transcript by running the installed Claude Code CLI (`claude -p`), which uses its own login
/// (e.g. a Claude Pro/Max subscription) instead of API credits. No tools, no saved session.
/// On any failure the raw transcript is returned so a dictation is never lost.
/// </summary>
public sealed class ClaudeCodePostProcessor(IOptions<VoiceTyperOptions> options, ILogger<ClaudeCodePostProcessor> logger)
    : ITextPostProcessor
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    /// <summary>Neutral working directory so no project CLAUDE.md is picked up.</summary>
    private static readonly string WorkingDirectory =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VoiceTyper", "claude-code");

    private readonly string _systemPrompt = CleanupPrompt.System(options.Value.Vocabulary);

    public async Task<string> ProcessAsync(string text, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(WorkingDirectory);
        var start = new ProcessStartInfo("claude")
        {
            WorkingDirectory = WorkingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in new[]
        {
            "-p", "--model", options.Value.PostProcessing.Model, "--effort", "low", "--tools", "",
            "--system-prompt", _systemPrompt, "--output-format", "text",
            "--no-session-persistence", "--disable-slash-commands", "--strict-mcp-config",
        })
        {
            start.ArgumentList.Add(arg);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            using var process = Process.Start(start)!;
            await process.StandardInput.WriteAsync(CleanupPrompt.User(text));
            process.StandardInput.Close();

            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var error = process.StandardError.ReadToEndAsync(timeout.Token);
            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw;
            }

            if (process.ExitCode != 0)
            {
                logger.LogWarning("Claude Code exited with {Code}: {Error}; using raw transcript", process.ExitCode, (await error).Trim());
                return text;
            }

            var cleaned = (await output).Trim();
            return cleaned.Length > 0 ? cleaned : text;
        }
        catch (Win32Exception ex)
        {
            logger.LogWarning(ex, "Claude Code CLI ('claude') not found; using raw transcript");
            return text;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Claude Code timed out after {Timeout}; using raw transcript", Timeout);
            return text;
        }
    }
}
