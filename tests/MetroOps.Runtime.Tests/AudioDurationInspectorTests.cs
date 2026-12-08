using System.Buffers.Binary;
using MetroOps.AiHost;

namespace MetroOps.Runtime.Tests;

public sealed class AudioDurationInspectorTests
{
    [Theory]
    [InlineData("audio/mpeg", 0.05224489795918367)]
    [InlineData("audio/wav", 1.5)]
    [InlineData("audio/ogg", 1)]
    [InlineData("audio/webm", 1.25)]
    [InlineData("audio/mp4", 2)]
    public void GetSecondsReadsSupportedFormats(string contentType, double expectedSeconds)
    {
        var duration = AudioDurationInspector.GetSeconds(AudioDurationFixtures.For(contentType), contentType);

        Assert.NotNull(duration);
        Assert.InRange(duration.Value, expectedSeconds - 0.001, expectedSeconds + 0.001);
    }

    [Fact]
    public void GetSecondsReturnsNullForMalformedOrTruncatedMedia()
    {
        Assert.Null(AudioDurationInspector.GetSeconds([0xff, 0xfb, 0x90], "audio/mpeg"));
        Assert.Null(AudioDurationInspector.GetSeconds(AudioDurationFixtures.Wave(1)[..^1], "audio/wav"));
        Assert.Null(AudioDurationInspector.GetSeconds(AudioDurationFixtures.OggOpus()[..^1], "audio/ogg"));
        Assert.Null(AudioDurationInspector.GetSeconds(AudioDurationFixtures.WebM()[..^1], "audio/webm"));
        Assert.Null(AudioDurationInspector.GetSeconds(AudioDurationFixtures.Mp4()[..^1], "audio/mp4"));
        Assert.Null(AudioDurationInspector.GetSeconds(AudioDurationFixtures.Wave(1), "audio/flac"));
    }
}

internal static class AudioDurationFixtures
{
    public static byte[] For(string contentType) => contentType switch
    {
        "audio/mpeg" => Mp3(),
        "audio/wav" => Wave(1.5),
        "audio/ogg" => OggOpus(),
        "audio/webm" => WebM(),
        "audio/mp4" => Mp4(),
        _ => throw new ArgumentOutOfRangeException(nameof(contentType))
    };

    public static byte[] Wave(double durationSeconds)
    {
        const int sampleRate = 1000;
        const int byteRate = sampleRate;
        var dataLength = (int)(durationSeconds * byteRate);
        var data = new byte[44 + dataLength];
        "RIFF"u8.CopyTo(data);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4), (uint)(data.Length - 8));
        "WAVEfmt "u8.CopyTo(data.AsSpan(8));
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(16), 16);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(20), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(22), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(24), sampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(28), byteRate);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(32), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(34), 8);
        "data"u8.CopyTo(data.AsSpan(36));
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(40), (uint)dataLength);
        return data;
    }

    public static byte[] OggOpus()
    {
        var headerPage = new byte[47];
        WriteOggPage(headerPage, 0, 0, 2, 19);
        "OpusHead"u8.CopyTo(headerPage.AsSpan(28));
        headerPage[36] = 1;
        headerPage[37] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(headerPage.AsSpan(38), 312);
        SetOggChecksum(headerPage);

        var audioPage = new byte[29];
        WriteOggPage(audioPage, 48_312, 1, 4, 1);
        audioPage[28] = 0x98;
        SetOggChecksum(audioPage);
        return [.. headerPage, .. audioPage];
    }

    public static byte[] WebM()
    {
        byte[] header =
        [
            0x1a, 0x45, 0xdf, 0xa3, 0x9f,
            0x42, 0x86, 0x81, 0x01,
            0x42, 0xf7, 0x81, 0x01,
            0x42, 0xf2, 0x81, 0x04,
            0x42, 0xf3, 0x81, 0x08,
            0x42, 0x82, 0x84, 0x77, 0x65, 0x62, 0x6d,
            0x42, 0x87, 0x81, 0x02,
            0x42, 0x85, 0x81, 0x02
        ];
        byte[] info = [0x15, 0x49, 0xa9, 0x66, 0x87, 0x44, 0x89, 0x84, 0x44, 0x9c, 0x40, 0x00];
        byte[] segment = [0x18, 0x53, 0x80, 0x67, 0xff];
        return [.. header, .. segment, .. info];
    }

    public static byte[] Mp4()
    {
        var data = new byte[140];
        BinaryPrimitives.WriteUInt32BigEndian(data, 24);
        "ftyp"u8.CopyTo(data.AsSpan(4));
        "isom"u8.CopyTo(data.AsSpan(8));
        "isom"u8.CopyTo(data.AsSpan(16));
        "iso2"u8.CopyTo(data.AsSpan(20));
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(24), 116);
        "moov"u8.CopyTo(data.AsSpan(28));
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(32), 108);
        "mvhd"u8.CopyTo(data.AsSpan(36));
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(52), 1000);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(56), 2000);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(60), 0x00010000);
        BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(64), 0x0100);
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(76), 0x00010000);
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(92), 0x00010000);
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(108), 0x40000000);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(136), 1);
        return data;
    }

    private static void WriteOggPage(Span<byte> page, long granule, uint sequence, byte flags, byte bodyLength)
    {
        "OggS"u8.CopyTo(page);
        page[5] = flags;
        BinaryPrimitives.WriteInt64LittleEndian(page[6..], granule);
        BinaryPrimitives.WriteUInt32LittleEndian(page[14..], 1);
        BinaryPrimitives.WriteUInt32LittleEndian(page[18..], sequence);
        page[26] = 1;
        page[27] = bodyLength;
    }

    private static void SetOggChecksum(Span<byte> page)
    {
        uint checksum = 0;
        foreach (var value in page)
        {
            checksum ^= (uint)value << 24;
            for (var bit = 0; bit < 8; bit++)
            {
                checksum = (checksum & 0x80000000) != 0
                    ? (checksum << 1) ^ 0x04c11db7
                    : checksum << 1;
            }
        }
        BinaryPrimitives.WriteUInt32LittleEndian(page[22..], checksum);
    }

    private static byte[] Mp3()
    {
        const int frameLength = 417;
        var data = new byte[frameLength * 2];
        for (var offset = 0; offset < data.Length; offset += frameLength)
        {
            data[offset] = 0xff;
            data[offset + 1] = 0xfb;
            data[offset + 2] = 0x90;
            data[offset + 3] = 0x64;
        }
        return data;
    }
}
