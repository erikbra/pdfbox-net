using PdfBox.Net.COS;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Common;
using PdfBox.Net.PDModel.Graphics.Color;
using PdfBox.Net.PDModel.Graphics.State;
using PdfBox.Net.Rendering;

namespace PdfBox.Net.Tests.Rendering;

public sealed class ProcessOverprintTest
{
    [Theory]
    [InlineData(false, 1, 0f, 0xFF00FF)]
    [InlineData(true, 0, 0f, 0xFF00FF)]
    [InlineData(true, 1, 0f, 0x0000FF)]
    [InlineData(true, 1, 0.00001f, 0xFF00FF)]
    [InlineData(true, 1, 0.25f, 0xBF00FF)]
    public void DirectCmykPreservesOnlyExactZerosInOverprintModeOne(bool overprint, int mode,
        float cyan, int expected)
    {
        using BufferedImage image = Render(content =>
        {
            content.SetGraphicsStateParameters(Overprint(overprint, false, mode));
            content.SetNonStrokingColor(cyan, 1f, 0f, 0f);
            content.AddRect(7, 5, 20, 20);
            content.Fill();
        });
        Assert.Equal(expected, image.GetRgb(15, 15) & 0xFFFFFF);
        Assert.Equal(0x00FFFF, image.GetRgb(2, 15) & 0xFFFFFF);
    }

    [Fact]
    public void ProcessSeparationWritesOnlyNamedPlateInModeZero()
    {
        using BufferedImage image = Render(content =>
        {
            PDSeparation magenta = new();
            magenta.SetColorantName("Magenta");
            content.SetGraphicsStateParameters(Overprint(true, false, 0));
            content.SetNonStrokingColor(new PDColor([1f], magenta));
            content.AddRect(0, 0, 18, 30);
            content.Fill();
            content.SetGraphicsStateParameters(Overprint(true, false, 1));
            content.SetNonStrokingColor(0f, 0f, 1f, 0f);
            content.AddRect(12, 0, 18, 30);
            content.Fill();
        });
        Assert.Equal(0x0000FF, image.GetRgb(5, 15) & 0xFFFFFF);
        Assert.Equal(0x000000, image.GetRgb(15, 15) & 0xFFFFFF);
        Assert.Equal(0x00FF00, image.GetRgb(25, 15) & 0xFFFFFF);
    }

    [Fact]
    public void ZeroInkOverprintLeavesUntrackedBackdropIntact()
    {
        using BufferedImage image = Render(content =>
        {
            content.SetNonStrokingColor(1f, 0f, 0f);
            content.AddRect(0, 0, 30, 30);
            content.Fill();
            content.SetGraphicsStateParameters(Overprint(true, false, 1));
            content.SetNonStrokingColor(0f, 0f, 0f, 0f);
            content.AddRect(0, 0, 30, 30);
            content.Fill();
        });
        Assert.Equal(0xFF0000, image.GetRgb(15, 15) & 0xFFFFFF);
    }

    [Fact]
    public void OverprintUsesStrokingFlagAndClippedBackdropAtDeviceScale()
    {
        using BufferedImage image = Render(content =>
        {
            content.SaveGraphicsState();
            content.MoveTo(0, 0);
            content.LineTo(30, 0);
            content.LineTo(0, 30);
            content.Clip();
            content.SetNonStrokingColor(0f, 0f, 1f, 0f);
            content.AddRect(0, 0, 30, 30);
            content.Fill();
            content.RestoreGraphicsState();
            PDExtendedGraphicsState state = Overprint(false, true, 1);
            state.SetLineWidth(4);
            content.SetGraphicsStateParameters(state);
            content.SetStrokingColor(0f, 1f, 0f, 0f);
            content.MoveTo(0, 15);
            content.LineTo(30, 15);
            content.Stroke();
        }, scale: 2f);
        Assert.Equal(0xFF0000, image.GetRgb(10, 30) & 0xFFFFFF);
        Assert.Equal(0x0000FF, image.GetRgb(50, 30) & 0xFFFFFF);
        Assert.Equal(0x00FFFF, image.GetRgb(50, 15) & 0xFFFFFF);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnsupportedBackdropDoesNotReuseEarlierCmyk(bool rgbGroup)
    {
        using BufferedImage image = Render(content =>
        {
            if (!rgbGroup)
            {
                PDExtendedGraphicsState opacity = new();
                opacity.SetNonStrokingAlphaConstant(0.5f);
                content.SaveGraphicsState();
                content.SetGraphicsStateParameters(opacity);
                content.SetNonStrokingColor(0f, 0f, 1f, 0f);
                content.AddRect(0, 0, 30, 30);
                content.Fill();
                content.RestoreGraphicsState();
            }
            content.SetGraphicsStateParameters(Overprint(true, false, 1));
            content.SetNonStrokingColor(0f, 1f, 0f, 0f);
            content.AddRect(0, 0, 30, 30);
            content.Fill();
        }, rgbGroup: rgbGroup);
        Assert.Equal(0xFF00FF, image.GetRgb(15, 15) & 0xFFFFFF);
    }

    private static PDExtendedGraphicsState Overprint(bool fill, bool stroke, int mode)
    {
        PDExtendedGraphicsState state = new();
        state.SetStrokingOverprintControl(stroke);
        state.SetNonStrokingOverprintControl(fill);
        state.SetOverprintMode(mode);
        return state;
    }

    private static BufferedImage Render(Action<PDPageContentStream> draw, float scale = 1f, bool rgbGroup = false)
    {
        using PDDocument document = new();
        PDPage page = new(new PDRectangle(30, 30));
        document.AddPage(page);
        if (rgbGroup)
        {
            COSDictionary group = new();
            group.SetItem(COSName.S, COSName.GetPDFName("Transparency"));
            group.SetItem(COSName.CS, COSName.GetPDFName("DeviceRGB"));
            ((COSDictionary)page.GetCOSObject()).SetItem(COSName.GetPDFName("Group"), group);
        }
        using (PDPageContentStream content = new(document, page))
        {
            content.SetNonStrokingColor(1f, 0f, 0f, 0f);
            content.AddRect(0, 0, 30, 30);
            content.Fill();
            draw(content);
        }
        return new PDFRenderer(document).RenderImage(0, scale, ImageType.RGB);
    }
}
