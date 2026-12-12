/*
 * Copyright (c) 2026 Erik A. Brandstadmoen.
 * Minimized PDFBOX-6175 regression cases for issue #652.
 *
 * PORT_MODE: native-test
 */

using PdfBox.Net.COS;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Font;
using PdfBox.Net.PDModel.Resources;

namespace PdfBox.Net.Tests;

public class LargeCidFontMemoryTest
{
    [Fact]
    public void WideVerticalMetricsStayCompactAndIncludeBothEndpoints()
    {
        COSDictionary dictionary = CreateDescendant();

        // Isolate metric parsing from font substitution, CMap loading and first-use initialization.
        _ = new MetricsFont(dictionary);
        long before = GC.GetAllocatedBytesForCurrentThread();
        MetricsFont font = new(dictionary);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // Even a single float per CID would require over 250 KiB for this range.
        Assert.InRange(allocated, 0, 64 * 1024);
        Assert.Equal(-1000f, font.GetVerticalDisplacementVectorY(0));
        foreach (int cid in new[] { 1, 32768, 65535 })
        {
            Assert.Equal(-950f, font.GetVerticalDisplacementVectorY(cid));
            Assert.Equal(420f, font.GetPositionVector(cid).GetX());
            Assert.Equal(810f, font.GetPositionVector(cid).GetY());
        }
    }

    [Fact]
    public void DirectType0FontsShareOneLiveIndirectDescendantAcrossResourceWrappers()
    {
        COSObject descendant = new(CreateDescendant(), new COSObjectKey(10, 0));
        COSArray descendants = [descendant];
        COSDictionary parent = new();
        parent.SetName(COSName.TYPE, "Font");
        parent.SetName(COSName.SUBTYPE, "Type0");
        parent.SetName(COSName.GetPDFName("Encoding"), "Identity-V");
        parent.SetItem(COSName.GetPDFName("DescendantFonts"), descendants);

        COSName name = COSName.GetPDFName("F1");
        COSDictionary fonts = new();
        fonts.SetItem(name, parent);
        COSDictionary resources = new();
        resources.SetItem(COSName.GetPDFName("Font"), fonts);
        DefaultResourceCache cache = new();

        // Recreate the per-resource direct cache deterministically while retaining the document cache.
        PDResources first = new(resources, cache);
        PDType0Font original = Assert.IsType<PDType0Font>(first.GetFont(name));
        Assert.Same(original, first.GetFont(name));
        PDType0Font reopened = Assert.IsType<PDType0Font>(new PDResources(resources, cache).GetFont(name));

        Assert.NotSame(original, reopened);
        PDCIDFont shared = Assert.IsType<PDCIDFontType0>(original.GetDescendantFont());
        Assert.Same(shared, cache.GetCIDFont(descendant));
        Assert.Same(shared, reopened.GetDescendantFont());
        Assert.Equal(-0.95f, reopened.GetDisplacement(65535).GetY());
    }

    private static COSDictionary CreateDescendant()
    {
        COSDictionary dictionary = new();
        dictionary.SetName(COSName.TYPE, "Font");
        dictionary.SetName(COSName.SUBTYPE, "CIDFontType0");
        dictionary.SetItem(COSName.GetPDFName("W2"), COSArray.OfCOSIntegers([1, 65535, -950, 420, 810]));
        return dictionary;
    }

    private sealed class MetricsFont(COSDictionary dictionary) : PDCIDFont(dictionary);
}
