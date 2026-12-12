using System.Text;
using PdfBox.Net.ContentStream;
using PdfBox.Net.GlyphLayout.SkiaSharp;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Common;
using PdfBox.Net.PDModel.Font;
using PdfBox.Net.Rendering;

namespace PdfBox.Net.Tests;

public class SkiaGlyphLayoutProcessorTest
{
    [Fact]
    public void LoadFont_RegistersType0Font()
    {
        using PDDocument document = new();
        using SkiaGlyphLayoutProcessor processor = new();
        using FileStream input = File.OpenRead(FontPath("LiberationSans-Regular.ttf"));

        PDType0Font font = processor.LoadFont(document, input);

        Assert.True(processor.SupportsFont(font));
        Assert.False(processor.SupportsFont(new PDType1Font(PDType1Font.FontName.HELVETICA)));
    }

    [Fact]
    public void ShowText_EmitsShapedGlyphIdsAndPositioning()
    {
        using PDDocument document = new();
        PDPage page = new();
        document.AddPage(page);

        using SkiaGlyphLayoutProcessor processor = new();
        SkiaGlyphLayoutProcessor.FontOptions options = new();
        options.SetKerningOn();

        using FileStream input = File.OpenRead(FontPath("LiberationSans-Regular.ttf"));
        PDType0Font font = processor.LoadFont(document, input, options);

        using (PDPageContentStream content = new(document, page))
        {
            content.BeginText();
            content.SetFont(font, 12);
            content.SetGlyphLayoutProcessor(processor);
            content.ShowText("AV");
            content.EndText();
        }

        string contentText = ReadContent(page);
        Assert.Contains("TJ", contentText);
        Assert.Contains("<0024", contentText);
        Assert.Contains("0039", contentText);
        Assert.DoesNotContain("<00410056>", contentText);
        Assert.DoesNotContain("(AV)", contentText);

        SkiaGlyphLayoutProcessor.ShapedGlyph[] glyphs = processor.ComputeGlyphs(font, "AV");
        Assert.True(font.GetWidth(glyphs[0].GlyphId) > glyphs[0].XAdvanceTextUnits);
    }

    [Fact]
    public void ShowText_CombiningDoubleAcuteRendersAboveAWithoutShiftingNextLetter()
    {
        using PDDocument document = new();
        PDPage page = new(new PDRectangle(160, 120));
        document.AddPage(page);
        using SkiaGlyphLayoutProcessor processor = new();
        using FileStream input = File.OpenRead(FontPath("LiberationSans-Regular.ttf"));
        PDType0Font font = processor.LoadFont(document, input);

        using (PDPageContentStream content = new(document, page))
        {
            content.BeginText();
            content.SetFont(font, 100);
            content.SetGlyphLayoutProcessor(processor);
            content.NewLineAtOffset(10, 10);
            content.ShowText("A\u030BA");
            content.EndText();
        }

        using MemoryStream saved = new();
        document.Save(saved);
        using PDDocument reloaded = Loader.LoadPDF(saved.ToArray());
        using BufferedImage image = new PDFRenderer(reloaded).RenderImage(0);

        // PDFBOX-4951. At 100 pt the caps start at row 41 and each A advances 67 px.
        // Sample inside each accent stroke and the second A's right foot.
        Assert.True(HasInk(32, 45, 22, 33), "Missing left accent above the first A.");
        Assert.True(HasInk(49, 62, 22, 33), "Missing right accent above the first A.");
        Assert.True(HasInk(132, 144, 102, 110), "The mark displaced the following A.");

        bool HasInk(int left, int right, int top, int bottom)
        {
            for (int y = top; y < bottom; y++)
            {
                for (int x = left; x < right; x++)
                {
                    if ((image.GetRgb(x, y) & 0xFFFFFF) < 0x808080)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }

    [Fact]
    public void ComputeGlyphs_UsesHarfBuzzGlyphMapping()
    {
        using PDDocument document = new();
        using SkiaGlyphLayoutProcessor processor = new();
        using FileStream input = File.OpenRead(FontPath("LiberationSans-Regular.ttf"));
        PDType0Font font = processor.LoadFont(document, input);

        SkiaGlyphLayoutProcessor.ShapedGlyph[] glyphs = processor.ComputeGlyphs(font, "AV");

        Assert.Equal([36, 57], glyphs.Select(glyph => glyph.GlyphId).ToArray());
        Assert.All(glyphs, glyph => Assert.True(glyph.XAdvanceTextUnits > 0));
    }

    [Fact]
    public void GetStringWidth_ReflectsKerning()
    {
        const string text = "AV";
        const float fontSize = 12;

        using PDDocument document = new();
        using SkiaGlyphLayoutProcessor processor = new();
        using FileStream plainInput = File.OpenRead(FontPath("LiberationSans-Regular.ttf"));
        using FileStream kernedInput = File.OpenRead(FontPath("LiberationSans-Regular.ttf"));

        PDType0Font plainFont = processor.LoadFont(document, plainInput);
        SkiaGlyphLayoutProcessor.FontOptions options = new();
        options.SetKerningOn();
        PDType0Font kernedFont = processor.LoadFont(document, kernedInput, options);

        float plainPdfWidth = plainFont.GetStringWidth(text) * plainFont.GetFontMatrix().GetScaleX() * fontSize;
        float kernedPdfWidth = kernedFont.GetStringWidth(text) * kernedFont.GetFontMatrix().GetScaleX() * fontSize;
        float plainLayoutWidth = processor.GetStringWidth(plainFont, fontSize, text);
        float kernedLayoutWidth = processor.GetStringWidth(kernedFont, fontSize, text);

        Assert.Equal(plainPdfWidth, kernedPdfWidth);
        Assert.True(kernedLayoutWidth < plainLayoutWidth);
    }

    [Fact]
    public void ComputeGlyphs_AppliesComplexScriptSubstitution()
    {
        using PDDocument document = new();
        using SkiaGlyphLayoutProcessor processor = new();
        SkiaGlyphLayoutProcessor.FontOptions options = new();
        options.SetLigaturesOn();

        using FileStream input = File.OpenRead(FontPath("Lohit-Bengali.ttf"));
        PDType0Font font = processor.LoadFont(document, input, options);

        SkiaGlyphLayoutProcessor.ShapedGlyph[] glyphs = processor.ComputeGlyphs(font, "\u0995\u09CD\u09B0");

        Assert.Single(glyphs);
        Assert.Equal(164, glyphs[0].GlyphId);
        Assert.True(glyphs[0].XAdvanceTextUnits > 0);
    }

    [Fact]
    public void ComputeGlyphs_ShapesThaiText()
    {
        const string thaiText = "\u0E01\u0E39\u0E01\u0E34\u0E19\u0E01\u0E49\u0E07\u0E1B\u0E34\u0E49\u0E07\u0E2D\u0E22\u0E39\u0E48\u0E43\u0E19\u0E16\u0E49\u0E33";

        using PDDocument document = new();
        using SkiaGlyphLayoutProcessor processor = new();
        SkiaGlyphLayoutProcessor.FontOptions options = new();
        options.SetKerningOn().SetLigaturesOn();

        using FileStream input = File.OpenRead(FontPath("NotoSansThai-Regular.ttf"));
        PDType0Font font = processor.LoadFont(document, input, options);

        SkiaGlyphLayoutProcessor.ShapedGlyph[] glyphs = processor.ComputeGlyphs(font, thaiText);

        Assert.True(glyphs.Length >= thaiText.EnumerateRunes().Count());
        Assert.All(glyphs, glyph => Assert.True(glyph.GlyphId > 0));
        Assert.Contains(glyphs, glyph => glyph.XAdvanceTextUnits == 0);
        Assert.Contains(glyphs, glyph => MathF.Abs(glyph.XOffsetTextUnits) > 0 || MathF.Abs(glyph.YOffsetDesignUnits) > 0);
    }

    [Fact]
    public void BidiTextRunResolver_MatchesJavaTextBidiForRepresentativeRuns()
    {
        AssertVisualRuns(
            "\u0646\u062D\u0646 \u0627\u0644\u0622\u0646 \u0641\u064A \u0634\u0647\u0631 \u0631\u0645\u0636\u0627\u0646 1447 \u0647\u062C\u0631\u064A",
            [
                ("\u0020\u0647\u062C\u0631\u064A", 1),
                ("1447", 2),
                ("\u0646\u062D\u0646 \u0627\u0644\u0622\u0646 \u0641\u064A \u0634\u0647\u0631 \u0631\u0645\u0636\u0627\u0646 ", 1),
            ]);

        AssertVisualRuns(
            "Guten Tag \u0627\u0644\u0633\u0644\u0627\u0645 \u0639\u0644\u064A\u0643\u0645 Good afternoon",
            [
                ("Guten Tag ", 0),
                ("\u0627\u0644\u0633\u0644\u0627\u0645 \u0639\u0644\u064A\u0643\u0645", 1),
                (" Good afternoon", 0),
            ]);

        AssertVisualRuns(
            "abc \u05D0\u05D1\u05D2 123 def",
            [
                ("abc ", 0),
                ("123", 2),
                ("\u05D0\u05D1\u05D2 ", 1),
                (" def", 0),
            ]);

        AssertVisualRuns(
            "abc (\u05D0\u05D1\u05D2) def",
            [
                ("abc (", 0),
                ("\u05D0\u05D1\u05D2", 1),
                (") def", 0),
            ]);

        AssertVisualRuns(
            "123 \u05D0\u05D1\u05D2 def",
            [
                ("def", 2),
                (" \u05D0\u05D1\u05D2 ", 1),
                ("123", 2),
            ]);

        AssertVisualRuns(
            "\u05D0\u05D1\u05D2 123 def",
            [
                ("def", 2),
                (" ", 1),
                ("123", 2),
                ("\u05D0\u05D1\u05D2 ", 1),
            ]);

        AssertVisualRuns(
            "abc \u05D0\u05D1\u05D2-123 def",
            [
                ("abc ", 0),
                ("123", 2),
                ("\u05D0\u05D1\u05D2-", 1),
                (" def", 0),
            ]);

        AssertVisualRuns(
            "\u0645\u0631\u062D\u0628\u0627 (abc) 123",
            [
                ("123", 2),
                (") ", 1),
                ("abc", 2),
                ("\u0645\u0631\u062D\u0628\u0627 (", 1),
            ]);

        AssertVisualRuns(
            "abc \u2067\u05D0\u05D1\u05D2 123\u2069 def",
            [
                ("abc \u2067", 0),
                ("123", 2),
                ("\u05D0\u05D1\u05D2 ", 1),
                ("\u2069 def", 0),
            ]);
    }

    private static string FontPath(string name)
    {
        return Path.Combine(AppContext.BaseDirectory, "Fixtures", "Fonts", name);
    }

    private static void AssertVisualRuns(string text, IReadOnlyList<(string Text, int BidiLevel)> expected)
    {
        (string Text, int BidiLevel)[] actual = BidiTextRunResolver.GetVisualRuns(text)
            .Select(run => (run.Text, run.BidiLevel))
            .ToArray();

        Assert.Equal(expected, actual);
    }

    private static string ReadContent(PDPage page)
    {
        using Stream stream = ((PDContentStream)page).GetContents()!;
        using StreamReader reader = new(stream, Encoding.ASCII);
        return reader.ReadToEnd();
    }
}
