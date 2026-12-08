using System.Buffers.Binary;
using MetroOps.AiHost;

namespace MetroOps.Runtime.Tests;

public sealed class AudioDurationInspectorTests
{
    [Theory]
    [InlineData("audio/mpeg", 10 * 1152d / 44100)]
    [InlineData("audio/wav", 1.5)]
    [InlineData("audio/ogg", 2)]
    [InlineData("audio/webm", 60.25)]
    [InlineData("audio/mp4", 61)]
    public void GetSecondsReadsSupportedFormats(string contentType, double expectedSeconds)
    {
        var duration = AudioDurationInspector.GetSeconds(AudioFixture(contentType), contentType);

        Assert.NotNull(duration);
        Assert.InRange(duration.Value, expectedSeconds - 0.001, expectedSeconds + 0.001);
    }

    [Fact]
    public void GetSecondsAcceptsMediaTypeAliasesAndParameters()
    {
        var duration = AudioDurationInspector.GetSeconds(Mp4(2), " AUDIO/X-M4A ; codecs=mp4a.40.2");

        Assert.Equal(2, duration);
    }

    [Fact]
    public void GetSecondsReturnsNullForMalformedOrTruncatedMedia()
    {
        Assert.Null(AudioDurationInspector.GetSeconds([0xff, 0xfb, 0x90], "audio/mpeg"));
        Assert.Null(AudioDurationInspector.GetSeconds(Wave(1.5)[..^1], "audio/wav"));
        Assert.Null(AudioDurationInspector.GetSeconds(OggOpus()[..^1], "audio/ogg"));
        Assert.Null(AudioDurationInspector.GetSeconds([0x44, 0x89, 0x84, 0x42, 0xf6], "audio/webm"));
        Assert.Null(AudioDurationInspector.GetSeconds(Mp4(2)[..^1], "audio/mp4"));
        Assert.Null(AudioDurationInspector.GetSeconds(Wave(1.5), "audio/flac"));
    }

    private static byte[] AudioFixture(string contentType) => contentType switch
    {
        "audio/mpeg" => Mp3(),
        "audio/wav" => Wave(1.5),
        "audio/ogg" => OggOpus(),
        "audio/webm" => WebM(60_250f),
        "audio/mp4" => Mp4(61),
        _ => throw new ArgumentOutOfRangeException(nameof(contentType))
    };

    private static byte[] Mp3()
    {
        const int frameLength = 417;
        var data = new byte[frameLength * 10];
        for (var offset = 0; offset < data.Length; offset += frameLength)
        {
            data[offset] = 0xff;
            data[offset + 1] = 0xfb;
            data[offset + 2] = 0x90;
            data[offset + 3] = 0;
        }
        return data;
    }

    private static byte[] Wave(double durationSeconds)
    {
        const int sampleRate = 8_000;
        const int byteRate = sampleRate * 2;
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
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(32), 2);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(34), 16);
        "data"u8.CopyTo(data.AsSpan(36));
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(40), (uint)dataLength);
        return data;
    }

    private static byte[] OggOpus()
    {
        const ushort preSkip = 312;
        var headerPage = OggPage(new byte[19], 0, header: true);
        "OpusHead"u8.CopyTo(headerPage.AsSpan(28));
        headerPage[36] = 1;
        headerPage[37] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(headerPage.AsSpan(38), preSkip);
        BinaryPrimitives.WriteUInt32LittleEndian(headerPage.AsSpan(40), 48_000);

        var tagsPage = OggPage("OpusTags"u8.ToArray(), 2 * 48_000 + preSkip, header: false);
        return [.. headerPage, .. tagsPage];
    }

    private static byte[] OggPage(byte[] body, long granule, bool header)
    {
        var page = new byte[28 + body.Length];
        "OggS"u8.CopyTo(page);
        page[5] = header ? (byte)2 : (byte)4;
        BinaryPrimitives.WriteInt64LittleEndian(page.AsSpan(6), granule);
        page[26] = 1;
        page[27] = (byte)body.Length;
        body.CopyTo(page, 28);
        return page;
    }

    private static byte[] WebM(float duration)
    {
        var data = new byte[7];
        data[0] = 0x44;
        data[1] = 0x89;
        data[2] = 0x84;
        BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(3), BitConverter.SingleToInt32Bits(duration));
        return data;
    }

    private static byte[] Mp4(uint durationSeconds)
    {
        const uint timescale = 1_000;
        var data = new byte[36];
        BinaryPrimitives.WriteUInt32BigEndian(data, (uint)data.Length);
        "moov"u8.CopyTo(data.AsSpan(4));
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(8), 28);
        "mvhd"u8.CopyTo(data.AsSpan(12));
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(28), timescale);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(32), durationSeconds * timescale);
        return data;
    }
}
