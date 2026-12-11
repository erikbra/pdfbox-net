/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PORT_MODE: native-test
 */

using PdfBox.Net.FontBox.TTF;

namespace PdfBox.Net.FontBox.Tests;

public class TTFNameRecordTest
{
    [Fact]
    public void PropertiesProxyJavaStyleAccessors()
    {
        NameRecord record = new();

        record.SetPlatformId(NameRecord.PLATFORM_WINDOWS);
        record.SetPlatformEncodingId(NameRecord.ENCODING_WINDOWS_UNICODE_BMP);
        record.SetLanguageId(NameRecord.LANGUAGE_WINDOWS_EN_US);
        record.SetNameId(NameRecord.NAME_FULL_FONT_NAME);
        record.SetStringLength(12);
        record.SetStringOffset(34);
        record.SetString("font name");

        Assert.Equal(NameRecord.PLATFORM_WINDOWS, record.PlatformId);
        Assert.Equal(NameRecord.ENCODING_WINDOWS_UNICODE_BMP, record.PlatformEncodingId);
        Assert.Equal(NameRecord.LANGUAGE_WINDOWS_EN_US, record.LanguageId);
        Assert.Equal(NameRecord.NAME_FULL_FONT_NAME, record.NameId);
        Assert.Equal(12, record.StringLength);
        Assert.Equal(34, record.StringOffset);
        Assert.Equal("font name", record.String);

        record.PlatformId = NameRecord.PLATFORM_MACINTOSH;
        record.String = "mac name";

        Assert.Equal(NameRecord.PLATFORM_MACINTOSH, record.GetPlatformId());
        Assert.Equal("mac name", record.GetString());
        Assert.Equal("mac name", record.Value);
    }

    [Fact]
    public void ReadsNameAtTheDeclaredStringStorageOffset()
    {
        // Format 0, one name record, and two padding bytes before string storage.
        byte[] bytes = [
            0, 0, 0, 1, 0, 20,
            0, 3, 0, 1, 4, 9, 0, 1, 0, 4, 0, 0,
            0, 0, 0, (byte)'O', 0, (byte)'K'
        ];
        using MemoryTTFDataStream data = new(bytes);
        using TrueTypeFont font = new(data);
        NamingTable table = new();
        table.SetLength((uint)bytes.Length);

        table.Read(font, data);

        Assert.Equal("OK", table.GetName(1, 3, 1, 0x0409));
    }
}
