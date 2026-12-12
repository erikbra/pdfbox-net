using PdfBox.Net.COS;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Common;
using PdfBox.Net.PDModel.Common.Function;
using PdfBox.Net.PDModel.Font;
using PdfBox.Net.PDModel.Graphics.Color;
using PdfBox.Net.PDModel.Graphics.Image;
using PdfBox.Net.PDModel.Graphics.Shading;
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
    public void ComplementaryFillsAndThinOverprintStrokeShareSubpixelCoverage()
    {
        using BufferedImage image = Render(content =>
        {
            // The blue surround and cyan inset together supply all four plates,
            // even though the earlier RGB paint cannot supply any of them.
            content.SetNonStrokingColor(1f, 0f, 0f);
            content.AddRect(0, 0, 30, 30);
            content.Fill();
            content.SetNonStrokingColor(1f, 1f, 0f, 0f);
            content.AddRect(0, 0, 30, 30);
            AddCross(content);
            content.Fill();
            content.SetNonStrokingColor(1f, 0f, 0f, 0f);
            AddCross(content);
            content.Fill();

            PDExtendedGraphicsState state = Overprint(true, true, 1);
            state.SetLineWidth(0.25f);
            content.SetGraphicsStateParameters(state);
            content.SetNonStrokingColor(0f, 1f, 0f, 0f);
            content.SetStrokingColor(0f, 1f, 0f, 0f);
            AddCross(content);
            content.FillAndStroke();
        });
        for (int y = 2; y < 28; y++)
        {
            for (int x = 2; x < 28; x++)
            {
                Assert.Equal(0x0000FF, image.GetRgb(x, y) & 0xFFFFFF);
            }
        }

        static void AddCross(PDPageContentStream content)
        {
            content.MoveTo(3, 4);
            content.LineTo(10, 15);
            content.LineTo(3, 26);
            content.LineTo(10, 26);
            content.LineTo(15, 19);
            content.LineTo(20, 26);
            content.LineTo(27, 26);
            content.LineTo(20, 15);
            content.LineTo(27, 4);
            content.LineTo(20, 4);
            content.LineTo(15, 11);
            content.LineTo(10, 4);
            content.ClosePath();
        }
    }

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(0.5f, 128)]
    public void OverprintPreservesOnlyTheExposedPartOfTheInset(float offset, int expectedGreen)
    {
        using BufferedImage image = Render(content =>
        {
            content.SetNonStrokingColor(1f, 1f, 0f, 0f);
            content.AddRect(0, 0, 30, 30);
            content.Fill();
            content.SetNonStrokingColor(1f, 0f, 0f, 0f);
            content.AddRect(7.25f, 3, 15, 24);
            content.Fill();
            content.SetGraphicsStateParameters(Overprint(true, false, 1));
            content.SetNonStrokingColor(0f, 1f, 0f, 0f);
            content.AddRect(7.25f + offset, 3, 15, 24);
            content.Fill();
        });
        int pixel = image.GetRgb(7, 15);
        Assert.Equal(0x0000FF, pixel & 0xFF00FF);
        Assert.InRange((pixel >> 8) & 255, expectedGreen - 2, expectedGreen + 2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void RadialDeviceNWritesNamedPlateIncludingZeroAcrossDisjointPaint(int mode)
    {
        using BufferedImage image = Render(content =>
        {
            content.SetNonStrokingColor(1f, 1f, 1f, 0f);
            content.AddRect(0, 0, 30, 30);
            content.Fill();
            content.SetNonStrokingColor(1f, 0f, 0f);
            content.AddRect(0, 0, 3, 30);
            content.Fill();
            content.SetGraphicsStateParameters(Overprint(true, false, mode));
            content.AddRect(5, 0, 25, 30);
            content.Clip();

            PDShadingType3 shading = new(new COSDictionary());
            shading.SetShadingType(3);
            shading.SetColorSpace(new PDDeviceN(["Magenta"], PDDeviceCMYK.Instance,
                Ramp([0, 0, 0, 0], [0, 1, 0, 0])));
            shading.SetCoords(COSArray.Of(15.5f, 14.5f, 0, 15.5f, 14.5f, 10));
            shading.SetExtend([COSBoolean.TRUE, COSBoolean.TRUE]);
            shading.SetFunction(Ramp([0], [1]));
            content.ShadingFill(shading);
        });
        Assert.Equal(0xFF0000, image.GetRgb(1, 15) & 0xFFFFFF);
        Assert.Equal(0x00FF00, image.GetRgb(15, 15) & 0xFFFFFF);
        Assert.InRange((image.GetRgb(20, 15) >> 8) & 255, 127, 128);
        Assert.Equal(0, image.GetRgb(28, 15) & 0xFFFFFF);

        static PDFunctionType2 Ramp(float[] start, float[] end)
        {
            COSDictionary function = new();
            function.SetInt(COSName.FUNCTION_TYPE, 2);
            function.SetItem(COSName.DOMAIN, COSArray.Of(0, 1));
            function.SetItem(COSName.GetPDFName("C0"), COSArray.Of(start));
            function.SetItem(COSName.GetPDFName("C1"), COSArray.Of(end));
            function.SetInt(COSName.N, 1);
            return new PDFunctionType2(function);
        }
    }

    [Fact]
    public void SpacesBetweenPaintsLeaveTheProcessBackdropIntact()
    {
        using BufferedImage image = Render(content =>
        {
            content.BeginText();
            content.SetFont(new PDType1Font(PDType1Font.FontName.HELVETICA), 10);
            content.NewLineAtOffset(12, 15);
            content.ShowText("   ");
            content.EndText();
            content.SetGraphicsStateParameters(Overprint(true, false, 1));
            content.SetNonStrokingColor(0f, 1f, 0f, 0f);
            content.AddRect(0, 0, 30, 30);
            content.Fill();
        });
        Assert.Equal(0x0000FF, image.GetRgb(15, 15) & 0xFFFFFF);
    }

    [Fact]
    public void DisjointMarksDoNotEvictTheLocalBackdrop()
    {
        using BufferedImage image = Render(content =>
        {
            content.SetNonStrokingColor(0f, 0f, 1f, 0f);
            for (int i = 0; i < 40; i++)
            {
                content.AddRect(i % 10, i / 10, 1, 1);
                content.Fill();
            }
            content.SetGraphicsStateParameters(Overprint(true, false, 1));
            content.SetNonStrokingColor(0f, 1f, 0f, 0f);
            content.AddRect(15, 0, 15, 30);
            content.Fill();
        });
        Assert.Equal(0x0000FF, image.GetRgb(20, 15) & 0xFFFFFF);
    }

    [Fact]
    public void SuppressedStrokeDoesNotWriteProcessPlates()
    {
        using BufferedImage image = Render(content =>
        {
            PDExtendedGraphicsState state = new();
            state.SetLineDashPattern(new PDLineDashPattern(new float[] { 0, 0 }, 0));
            state.SetLineWidth(4);
            content.SetGraphicsStateParameters(state);
            content.SetStrokingColor(0f, 0f, 1f, 0f);
            content.MoveTo(0, 15);
            content.LineTo(30, 15);
            content.Stroke();
            content.SetGraphicsStateParameters(Overprint(true, false, 1));
            content.SetNonStrokingColor(0f, 1f, 0f, 0f);
            content.AddRect(0, 0, 30, 30);
            content.Fill();
        });
        Assert.Equal(0x0000FF, image.GetRgb(15, 15) & 0xFFFFFF);
    }

    [Fact]
    public void UnsupportedBorderInvalidatesTheStrokeButPreservesTheInterior()
    {
        using BufferedImage image = Render(content =>
        {
            PDExtendedGraphicsState state = new();
            state.SetLineWidth(4);
            content.SetGraphicsStateParameters(state);
            content.SetStrokingColor(1f, 0f, 0f);
            content.AddRect(3, 3, 24, 24);
            content.Stroke();
            content.SetGraphicsStateParameters(Overprint(true, false, 1));
            content.SetNonStrokingColor(0f, 1f, 0f, 0f);
            content.AddRect(0, 0, 30, 30);
            content.Fill();
        });
        Assert.Equal(0xFF00FF, image.GetRgb(3, 15) & 0xFFFFFF);
        Assert.Equal(0x0000FF, image.GetRgb(15, 15) & 0xFFFFFF);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ClippedSampledImageReplacesAllPlatesAtSharedEdges(int mode)
    {
        using BufferedImage image = Render(content =>
        {
            content.SetNonStrokingColor(0f, 1f, 0f, 0f);
            content.AddRect(0, 0, 30, 30);
            content.Fill();
            content.SetNonStrokingColor(0f, 0f, 0f, 1f);
            content.AddRect(7.25f, 5, 15, 20);
            content.Fill();
            content.SetGraphicsStateParameters(Overprint(true, false, mode));
            content.AddRect(7.25f, 5, 15, 20);
            content.Clip();

            PDStream stream = new();
            using (Stream data = stream.CreateOutputStream())
            {
                data.WriteByte(0);
            }
            COSStream dictionary = stream.GetCOSObject();
            dictionary.SetInt(COSName.WIDTH, 1);
            dictionary.SetInt(COSName.HEIGHT, 1);
            dictionary.SetInt(COSName.BITS_PER_COMPONENT, 8);
            dictionary.SetItem(COSName.COLORSPACE, PDIndexed.Create(PDDeviceCMYK.Instance, 0, [0, 255, 0, 0]));
            content.DrawImage(new PDImageXObject(stream, null), 0, 0, 30, 30);
        });
        for (int x = 0; x < 30; x++)
        {
            Assert.Equal(0xFF00FF, image.GetRgb(x, 15) & 0xFFFFFF);
        }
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
