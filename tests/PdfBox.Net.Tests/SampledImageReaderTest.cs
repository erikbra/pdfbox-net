using PdfBox.Net.COS;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Graphics.Image;

namespace PdfBox.Net.Tests;

// The PDFBox image-size setting is process-wide.
[CollectionDefinition(DisableParallelization = true)]
public sealed class ImageSizeSettingCollection;

[Collection<ImageSizeSettingCollection>]
public class SampledImageReaderTest : IDisposable
{
    private readonly string? _previousLimit = Environment.GetEnvironmentVariable(SampledImageReader.SyspropImageSize);

    public void Dispose() => Environment.SetEnvironmentVariable(SampledImageReader.SyspropImageSize, _previousLimit);

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("invalid")]
    [InlineData("9223372036854775808")]
    public void InvalidOrMissingLimitUsesDefaultBeforeDecoding(string? value)
    {
        Environment.SetEnvironmentVariable(SampledImageReader.SyspropImageSize, value);
        using PDDocument document = new();
        PDImageXObject image = LosslessFactory.CreateFromRawData(document, [0], 1, 1, 8, 1);
        COSStream dictionary = image.GetCOSObject()!;
        dictionary.SetInt(COSName.WIDTH, 65536);
        dictionary.SetInt(COSName.HEIGHT, 65536);
        dictionary.SetName(COSName.FILTER, "InvalidFilter");

        IOException error = Assert.Throws<IOException>(() => SampledImageReader.GetRGBImage(image));
        Assert.Contains("larger than 1000000000", error.Message);
        Assert.Contains(SampledImageReader.SyspropImageSize, error.Message);
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(3, 3)]
    [InlineData(4, 4)]
    public void LimitBoundsBothSourceAndRgbOutput(int components, int requiredBytes)
    {
        using PDDocument document = new();
        PDImageXObject image = LosslessFactory.CreateFromRawData(document, new byte[components], 1, 1, 8, components);

        Environment.SetEnvironmentVariable(SampledImageReader.SyspropImageSize, (requiredBytes - 1).ToString());
        Assert.Throws<IOException>(() => SampledImageReader.GetRGBImage(image));
        Environment.SetEnvironmentVariable(SampledImageReader.SyspropImageSize, requiredBytes.ToString());
        Assert.Equal(3, SampledImageReader.GetRGBImage(image).Length);
    }

    [Theory]
    [InlineData(0, 1, 8)]
    [InlineData(1, -1, 8)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 1, -1)]
    [InlineData(int.MaxValue, int.MaxValue, 8)]
    [InlineData(int.MaxValue, 1, 8)]
    public void InvalidInlineRasterFailsWithIOExceptionEvenWithMaximumOverride(int width, int height, int bpc)
    {
        Environment.SetEnvironmentVariable(SampledImageReader.SyspropImageSize, long.MaxValue.ToString());
        COSDictionary parameters = new();
        parameters.SetInt(COSName.WIDTH, width);
        parameters.SetInt(COSName.HEIGHT, height);
        parameters.SetInt(COSName.BITS_PER_COMPONENT, bpc);
        parameters.SetName(COSName.COLORSPACE, "DeviceRGB");
        PDInlineImage image = new(parameters, [0], null);

        Assert.Throws<IOException>(() => SampledImageReader.GetRGBImage(image));
    }
}
