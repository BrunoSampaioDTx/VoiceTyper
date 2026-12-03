using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceTyper.Core.Abstractions;
using VoiceTyper.Core.Options;
using VoiceTyper.Infrastructure.Interop;

namespace VoiceTyper.Infrastructure.Transcription;

/// <summary>Local transcription with transcribe.cpp (GGUF models such as Parakeet; Vulkan or CPU).</summary>
public sealed class TranscribeCppTranscriber(
    IModelProvider modelProvider,
    IOptions<VoiceTyperOptions> options,
    ILogger<TranscribeCppTranscriber> logger) : ITranscriber, IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IntPtr _session;

    public async Task InitializeAsync(IProgress<double>? downloadProgress = null, CancellationToken cancellationToken = default)
    {
        var path = await modelProvider.GetModelPathAsync(downloadProgress, cancellationToken);

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_session != IntPtr.Zero)
                return;

            var expected = TranscribeNative.AbiStructSize(TranscribeNative.AbiRunParams);
            if (expected != (nuint)Marshal.SizeOf<TranscribeNative.RunParams>())
                throw new TranscriptionException($"transcribe.cpp ABI mismatch: native run params size is {expected}.");

            TranscribeNative.Check(TranscribeNative.InitBackendsDefault(), "Backend init");
            TranscribeNative.Check(TranscribeNative.Open(path, IntPtr.Zero, IntPtr.Zero, out _session), "Model load");

            var backend = TranscribeNative.Utf8(TranscribeNative.ModelBackend(TranscribeNative.GetModel(_session)));
            logger.LogInformation("Loaded {Model} on {Backend}", Path.GetFileName(path), backend);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<string> TranscribeAsync(float[] samples, CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_session == IntPtr.Zero)
                throw new InvalidOperationException("Transcriber is not initialized.");

            return await Task.Run(() => Run(samples), cancellationToken);
        }
        finally
        {
            _lock.Release();
        }
    }

    private unsafe string Run(float[] samples)
    {
        var parameters = new TranscribeNative.RunParams();
        TranscribeNative.RunParamsInit(ref parameters);

        var language = options.Value.Language;
        var languagePtr = string.IsNullOrWhiteSpace(language) ? IntPtr.Zero : Marshal.StringToCoTaskMemUTF8(language);
        try
        {
            parameters.Language = languagePtr;
            fixed (float* pcm = samples)
            {
                TranscribeNative.Check(TranscribeNative.Run(_session, pcm, samples.Length, ref parameters), "Transcription");
            }

            return (TranscribeNative.Utf8(TranscribeNative.FullText(_session)) ?? string.Empty).Trim();
        }
        finally
        {
            Marshal.FreeCoTaskMem(languagePtr);
        }
    }

    public void Dispose()
    {
        if (_session != IntPtr.Zero)
        {
            TranscribeNative.SessionFree(_session);
            _session = IntPtr.Zero;
        }

        _lock.Dispose();
    }
}
