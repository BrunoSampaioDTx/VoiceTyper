using System.Runtime.InteropServices;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using VoiceTyper.Core;

namespace VoiceTyper.Infrastructure.Audio;

/// <summary>Converts captured audio (any WASAPI format) to mono float32 at <see cref="AudioFormat.SampleRate"/>.</summary>
public static class AudioConverter
{
    public static float[] ToMono16k(byte[] data, WaveFormat format)
    {
        if (data.Length == 0)
            return [];

        // WASAPI reports WaveFormatExtensible, which NAudio's sample converters do not accept.
        if (format is WaveFormatExtensible extensible)
            format = extensible.ToStandardWaveFormat();

        using var stream = new RawSourceWaveStream(new MemoryStream(data), format);
        var interleaved = ReadAll(stream.ToSampleProvider());

        var channels = format.Channels;
        var mono = new float[interleaved.Length / channels];
        for (var i = 0; i < mono.Length; i++)
        {
            float sum = 0;
            for (var c = 0; c < channels; c++)
                sum += interleaved[i * channels + c];
            mono[i] = sum / channels;
        }

        if (format.SampleRate == AudioFormat.SampleRate)
            return mono;

        var resampler = new WdlResamplingSampleProvider(new ArraySampleProvider(mono, format.SampleRate), AudioFormat.SampleRate);
        return ReadAll(resampler);
    }

    /// <summary>Peak absolute sample (0..1) of a raw buffer; supports 32-bit float and 16-bit PCM.</summary>
    public static float PeakLevel(ReadOnlySpan<byte> data, WaveFormat format)
    {
        float peak = 0;
        if (format.BitsPerSample == 32)
        {
            foreach (var s in MemoryMarshal.Cast<byte, float>(data))
                peak = Math.Max(peak, Math.Abs(s));
        }
        else if (format.BitsPerSample == 16)
        {
            foreach (var s in MemoryMarshal.Cast<byte, short>(data))
                peak = Math.Max(peak, Math.Abs(s / 32768f));
        }

        return Math.Min(peak, 1f);
    }

    private static float[] ReadAll(ISampleProvider provider)
    {
        var result = new List<float>();
        var buffer = new float[provider.WaveFormat.SampleRate * provider.WaveFormat.Channels];
        int read;
        while ((read = provider.Read(buffer, 0, buffer.Length)) > 0)
            result.AddRange(buffer.AsSpan(0, read));
        return [.. result];
    }

    private sealed class ArraySampleProvider(float[] samples, int sampleRate) : ISampleProvider
    {
        private int _position;

        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 1);

        public int Read(float[] buffer, int offset, int count)
        {
            var n = Math.Min(count, samples.Length - _position);
            Array.Copy(samples, _position, buffer, offset, n);
            _position += n;
            return n;
        }
    }
}
