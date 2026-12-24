namespace MediaRenamer.Providers.Tests.TestHelpers;

/// <summary>Tiny audio files for tag tests.</summary>
internal static class SilentAudio
{
    /// <summary>A few silent MPEG-1 Layer III frames (128 kbit/s, 44.1 kHz), enough for TagLib to read and write tags.</summary>
    public static string Mp3(string path)
    {
        var frame = new byte[417];
        frame[0] = 0xFF;
        frame[1] = 0xFB;
        frame[2] = 0x90;
        frame[3] = 0x64;
        using var stream = File.Create(path);
        for (var i = 0; i < 20; i++)
        {
            stream.Write(frame);
        }

        return path;
    }

    /// <summary>A FLAC header with its STREAMINFO block (44.1 kHz, stereo, 16 bit) and no audio: TagLib adds a comment block.</summary>
    public static string Flac(string path)
    {
        byte[] streamInfo =
        [
            0x10, 0x00, 0x10, 0x00, // Block size 4096 (min and max).
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // Frame sizes unknown.
            0x0A, 0xC4, 0x42, 0xF0, 0x00, 0x00, 0x00, 0x00, // 44100 Hz, 2 channels, 16 bit, no samples.
            .. new byte[16], // MD5 unknown.
        ];
        using var stream = File.Create(path);
        stream.Write("fLaC"u8);
        stream.Write([0x80, 0x00, 0x00, (byte)streamInfo.Length]); // Last block, STREAMINFO.
        stream.Write(streamInfo);
        return path;
    }
}
