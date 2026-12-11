using System.Text.RegularExpressions;
using PdfBox.Net.PDModel;
using PdfBox.Net.Text;

namespace PdfBox.Net.Tests;

public sealed class GlyphLayoutActualTextFixtureTest
{
    [Theory]
    [InlineData("GlyphLayoutBidi_ActualText.pdf")]
    [InlineData("GlyphLayoutDIN91379Form_ActualText.pdf")]
    [InlineData("GlyphLayoutDIN91379_ActualText.pdf")]
    [InlineData("GlyphLayoutLigaturesAndKerning_ActualText.pdf")]
    [InlineData("GlyphLayoutSMP_ActualText.pdf")]
    public void FixtureMatchesApacheTextExtraction(string file)
    {
        string path = Path.Combine("Fixtures", "TextExtraction", "Issue974", file);
        using PDDocument document = Loader.LoadPDF(path);
        string actual = new PDFTextStripper().GetText(document);
        string expected = File.ReadAllText(path + ".txt");

        static string Normalize(string value) => Regex.Replace(value, @"\s+", " ").Trim();
        Assert.Equal(Normalize(expected), Normalize(actual));
    }
}
