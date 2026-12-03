using NAudio.Wave;
using VoiceTyper.Core;
using VoiceTyper.Infrastructure.Audio;

namespace VoiceTyper.Tests;

public class AudioConverterTests
{
    [Fact]
    public void ToMono16k_StereoFloat48k_DownmixesAndResamples()
    {
        // 1 s of 48 kHz stereo float (WASAPI's usual mix format): left 0.5, right 0.1.
        var format = new WaveFormatExtensible(48_000, 32, 2);
        var samples = Enumerable.Range(0, 48_000).SelectMany(_ => new[] { 0.5f, 0.1f }).ToArray();

        var result = AudioConverter.ToMono16k(ToBytes(samples), format);

        Assert.InRange(result.Length, AudioFormat.SampleRate - 100, AudioFormat.SampleRate + 100);
        Assert.InRange(result[AudioFormat.SampleRate / 2], 0.29f, 0.31f);
    }

    [Fact]
    public void ToMono16k_Mono16k_ReturnsSamplesUnchanged()
    {
        var samples = new[] { 0.1f, -0.2f, 0.3f };

        var result = AudioConverter.ToMono16k(ToBytes(samples), WaveFormat.CreateIeeeFloatWaveFormat(16_000, 1));

        Assert.Equal(samples, result);
    }

    [Fact]
    public void ToMono16k_Empty_ReturnsEmpty()
    {
        Assert.Empty(AudioConverter.ToMono16k([], WaveFormat.CreateIeeeFloatWaveFormat(48_000, 2)));
    }

    [Fact]
    public void PeakLevel_Float32_ReturnsMaxAbsoluteSample()
    {
        var level = AudioConverter.PeakLevel(ToBytes([0.1f, -0.7f, 0.3f]), WaveFormat.CreateIeeeFloatWaveFormat(48_000, 1));

        Assert.Equal(0.7f, level, 3);
    }

    [Fact]
    public void PeakLevel_Pcm16_ReturnsNormalizedMax()
    {
        short[] samples = [1000, -16384, 200];
        var bytes = new byte[samples.Length * sizeof(short)];
        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);

        var level = AudioConverter.PeakLevel(bytes, new WaveFormat(16_000, 16, 1));

        Assert.Equal(0.5f, level, 3);
    }

    private static byte[] ToBytes(float[] samples)
    {
        var bytes = new byte[samples.Length * sizeof(float)];
        Buffer.BlockCopy(samples, 0, bytes, 0, bytes.Length);
        return bytes;
    }
}
