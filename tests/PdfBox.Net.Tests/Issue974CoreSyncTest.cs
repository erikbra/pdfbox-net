using PdfBox.Net.ContentStream;
using PdfBox.Net.COS;
using PdfBox.Net.PDModel;
using PdfBox.Net.IO;
using PdfBox.Net.PDModel.Common.Function;
using PdfBox.Net.PDModel.Encryption;
using PdfBox.Net.PDModel.Fdf;
using PdfBox.Net.PDModel.Interactive.DigitalSignature;
using PdfBox.Net.PdfParser;

namespace PdfBox.Net.Tests;

public class Issue974CoreSyncTest
{
    [Fact]
    public void CosIntegerEqualityUsesAllSixtyFourBits()
    {
        COSInteger small = COSInteger.Get(1);
        COSInteger large = COSInteger.Get(4_294_967_297);

        Assert.NotEqual(small, large);
        Assert.Equal(small.IntValue(), large.IntValue());
    }

    [Fact]
    public void DecodedStreamIsReleasedToTheDocumentCache()
    {
        using TrackingStreamCache cache = new();
        using COSStream stream = new(cache);
        using (Stream output = stream.CreateOutputStream(COSName.FLATE_DECODE))
        {
            output.Write("page content"u8);
        }

        int buffersBeforeDecode = cache.Buffers.Count;
        bool[] closedBeforeDecode = cache.Buffers.Select(static buffer => buffer.IsClosed()).ToArray();
        using (COSInputStream input = stream.CreateInputStream())
        {
            Assert.Equal((int)'p', input.ReadByte());
            Assert.Equal(buffersBeforeDecode + 1, cache.Buffers.Count);
            Assert.False(cache.Buffers[^1].IsClosed());
        }

        Assert.Equal(closedBeforeDecode, cache.Buffers.Take(buffersBeforeDecode).Select(static buffer => buffer.IsClosed()));
        Assert.True(cache.Buffers[^1].IsClosed());
    }

    [Fact]
    public void PageContentDecodingRespectsConfiguredStreamCache()
    {
        using TrackingStreamCache cache = new();
        using COSStream stream = new(cache);
        using (Stream output = stream.CreateOutputStream(COSName.FLATE_DECODE))
        {
            output.Write("q Q"u8);
        }

        PDPage page = new();
        ((COSDictionary)page.GetCOSObject()).SetItem(COSName.CONTENTS, stream);
        int buffersBeforeDecode = cache.Buffers.Count;
        using (Stream input = ((PDContentStream)page).GetContents()!)
        {
            Assert.Equal((int)'q', input.ReadByte());
            Assert.True(cache.Buffers.Count > buffersBeforeDecode);
        }
        Assert.True(cache.Buffers[^1].IsClosed());

        buffersBeforeDecode = cache.Buffers.Count;
        using (RandomAccessRead reader = page.GetContentsForStreamParsing()!)
        {
            Assert.Equal((int)'q', reader.Read());
            Assert.True(cache.Buffers.Count > buffersBeforeDecode);
        }
        Assert.True(cache.Buffers[^1].IsClosed());
    }

    [Theory]
    [InlineData("(one\rtwo\r\nthree\nfour)", "one\ntwo\nthree\nfour")]
    [InlineData("(one\\\r\n\r\ntwo)", "one\ntwo")]
    public void LiteralStringsNormalizeLineBreaksAndContinueOnlyOneLine(string literal, string expected)
    {
        Assert.Equal(expected, Assert.IsType<COSString>(COSParser.Parse(literal)).GetString());
        using MemoryStream stream = new(System.Text.Encoding.ASCII.GetBytes(literal));
        Assert.Equal(expected, Assert.IsType<COSString>(Assert.Single(PDFStreamParser.Parse(stream))).GetString());
    }

    [Fact]
    public void PdfStringSerializationPreservesCarriageReturnBytes()
    {
        byte[] original = [(byte)'A', 0x0D, (byte)'B', 0x0D, 0x0A, 0xE8];
        COSString value = new(original);
        using MemoryStream output = new();
        value.WritePDF(output);
        output.Position = 0;

        Assert.Equal(original, Assert.IsType<COSString>(COSParser.Parse(output)).GetBytes());
    }

    [Fact]
    public void ByteRangeCanBeValidWithAnAppendedRevision()
    {
        PDSignature signature = new();
        signature.SetContents([0xab]);
        signature.SetByteRange([0, 3, 7, 4]);

        using RandomAccessReadBuffer original = new("pdf<ab>tail"u8.ToArray());
        using RandomAccessReadBuffer updated = new("pdf<AB>tailnext"u8.ToArray());

        Assert.True(signature.CoversWholeDocument(original));
        Assert.True(signature.IsByteRangeValid(updated));
        Assert.False(signature.CoversWholeDocument(updated));
    }

    [Fact]
    public void SampledFunctionTreatsMissingSamplesAsZero()
    {
        using COSStream stream = new();
        stream.SetInt(COSName.FUNCTION_TYPE, 0);
        stream.SetItem(COSName.DOMAIN, COSArray.Of(0f, 1f));
        stream.SetItem(COSName.RANGE, COSArray.Of(0f, 1f));
        stream.SetItem(COSName.SIZE, COSArray.Of(2));
        stream.SetInt(COSName.GetPDFName("BitsPerSample"), 8);
        using (Stream output = stream.CreateOutputStream())
        {
            output.WriteByte(255);
        }

        PDFunctionType0 function = new(stream);
        Assert.Equal(1, Assert.Single(function.Eval([0f])));
        Assert.Equal(0, Assert.Single(function.Eval([1f])));
    }

    [Fact]
    public void ProtectionPolicyDefaultsToAes256()
    {
        Assert.Equal(256, new StandardProtectionPolicy("owner", "reader", new AccessPermission()).GetEncryptionKeyLength());
    }

    [Fact]
    public void FdfXmlEscapesFieldNamesAndPreservesUnicode()
    {
        const string name = "Amount & \"currency\"";
        const string value = "€ < CHF > 😀";
        FDFField field = new();
        field.SetPartialFieldName(name);
        field.SetValue(value);
        using StringWriter output = new();
        field.WriteXml(output);

        System.Xml.XmlDocument parsed = new();
        parsed.LoadXml(output.ToString());

        Assert.Equal(name, parsed.DocumentElement!.GetAttribute("name"));
        Assert.Equal(value, parsed.DocumentElement["value"]!.InnerText);
    }

    private sealed class TrackingStreamCache : RandomAccessStreamCache
    {
        public List<RandomAccessReadWriteBuffer> Buffers { get; } = [];

        public IO.RandomAccess CreateBuffer()
        {
            RandomAccessReadWriteBuffer buffer = new();
            Buffers.Add(buffer);
            return buffer;
        }

        public void Close() => Dispose();

        public void Dispose()
        {
            foreach (RandomAccessReadWriteBuffer buffer in Buffers)
            {
                buffer.Close();
            }
        }
    }
}
