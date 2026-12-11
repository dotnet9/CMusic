namespace CMusic.Modules.Music.TestSupport;

/// <summary>造最小 PCM WAV(单声道 16 位 440Hz 正弦,无标签):开库首扫能读到时长、按文件名回退歌名。</summary>
public static class WavFile
{
    private const int SampleRate = 8000;

    /// <summary>写一首 <paramref name="seconds" /> 秒的 WAV 到指定路径。</summary>
    public static void Write(string path, double seconds = 0.5)
    {
        var samples = (int)(SampleRate * seconds);
        using var wav = File.Create(path);
        using var writer = new BinaryWriter(wav);
        writer.Write("RIFF"u8);
        writer.Write(36 + samples * 2);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write((short)1); // 单声道
        writer.Write(SampleRate);
        writer.Write(SampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(samples * 2);
        for (var i = 0; i < samples; i++)
        {
            writer.Write((short)(short.MaxValue * Math.Sin(2 * Math.PI * 440 * i / SampleRate)));
        }
    }
}
