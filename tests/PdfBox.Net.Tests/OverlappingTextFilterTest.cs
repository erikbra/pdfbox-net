using PdfBox.Net.PDModel.Font;
using PdfBox.Net.Text;
using PdfBox.Net.Util;

namespace PdfBox.Net.Tests;

public class OverlappingTextFilterTest
{
    [Theory]
    [InlineData(98f, 100f, false)]
    [InlineData(102f, 100f, true)]
    [InlineData(100f, 98f, false)]
    [InlineData(100f, 102f, true)]
    public void AcceptIncludesLowerBoundsAndExcludesUpperBounds(float previousX, float previousY, bool expected)
    {
        OverlappingTextFilter filter = new();
        Assert.True(filter.Accept(CreatePosition(previousX, previousY, 6f)));

        Assert.Equal(expected, filter.Accept(CreatePosition(100f, 100f, 6f)));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void AcceptKeepsTextWithNoUsableTolerance(float width)
    {
        OverlappingTextFilter filter = new();
        Assert.True(filter.Accept(CreatePosition(100f, 100f, 6f)));

        Assert.True(filter.Accept(CreatePosition(100f, 100f, width)));
    }

    private static TextPosition CreatePosition(float x, float y, float width)
    {
        const float pageHeight = 800f;
        return new TextPosition(0, 600f, pageHeight, Matrix.GetTranslateInstance(x, pageHeight - y),
            x + width, pageHeight - y, 12f, width, 3f, "A", ['A'],
            new PDType1Font(PDType1Font.FontName.HELVETICA), 12f, 12);
    }
}
