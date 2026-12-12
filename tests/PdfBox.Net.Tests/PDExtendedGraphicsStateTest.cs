using PdfBox.Net.COS;
using PdfBox.Net.PDModel.Graphics;
using PdfBox.Net.PDModel.Graphics.State;

namespace PdfBox.Net.Tests;

public class PDExtendedGraphicsStateTest
{
    [Theory]
    [InlineData(true, null, true, true)]
    [InlineData(false, null, false, false)]
    [InlineData(true, false, true, false)]
    [InlineData(null, true, false, true)]
    [InlineData(null, null, false, true)]
    public void CopyIntoGraphicsState_RespectsOverprintDefaults(
        bool? stroke, bool? fill, bool expectedStroke, bool expectedFill)
    {
        PDGraphicsState state = new();
        state.SetOverprint(false);
        state.SetNonStrokingOverprint(stroke != true);
        PDExtendedGraphicsState ext = new();
        if (stroke.HasValue) ext.SetStrokingOverprintControl(stroke.Value);
        if (fill.HasValue) ext.SetNonStrokingOverprintControl(fill.Value);

        ext.CopyIntoGraphicsState(state);

        Assert.Equal(expectedStroke, state.IsOverprint());
        Assert.Equal(expectedFill, state.IsNonStrokingOverprint());
    }

    [Fact]
    public void CopyIntoGraphicsState_AppliesAlphaBlendAndLineJoin()
    {
        PDExtendedGraphicsState ext = new();
        ext.SetStrokingAlphaConstant(0.25f);
        ext.SetNonStrokingAlphaConstant(0.75f);
        ext.SetBlendMode(BlendMode.MULTIPLY);
        ext.SetLineJoinStyle(2);

        PDGraphicsState gs = new();
        ext.CopyIntoGraphicsState(gs);

        Assert.Equal(0.25f, gs.GetAlphaConstant());
        Assert.Equal(0.75f, gs.GetNonStrokeAlphaConstant());
        Assert.Equal(BlendMode.MULTIPLY, gs.GetBlendMode());
        Assert.Equal(2, gs.GetLineJoin());
    }

    [Fact]
    public void GetLineDashPattern_ReadsDashArrayAndPhase()
    {
        COSArray dash = new();
        dash.Add(COSArray.Of(3f, 1f));
        dash.Add(COSInteger.Get(2));

        COSDictionary dict = new();
        dict.SetItem(COSName.GetPDFName("D"), dash);

        PDExtendedGraphicsState ext = new(dict);
        PDLineDashPattern? pattern = ext.GetLineDashPattern();

        Assert.NotNull(pattern);
        Assert.Equal(2, pattern!.GetPhase());
        Assert.Equal(new[] { 3f, 1f }, pattern.GetDashArray());
    }
}
