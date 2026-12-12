/*
 * Copyright (c) 2026 Erik A. Brandstadmoen.
 * Native regression coverage for isolated DeviceCMYK group coverage (#906).
 * PORT_MODE: native-test
 *
 * Licensed to the Apache Software Foundation (ASF) under one or more
 * contributor license agreements. See the NOTICE file distributed with
 * this work for additional information regarding copyright ownership.
 * The ASF licenses this file to You under the Apache License, Version 2.0
 * (the "License"); you may not use this file except in compliance with
 * the License. You may obtain a copy of the License at
 * http://www.apache.org/licenses/LICENSE-2.0
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using System.Text;
using PdfBox.Net.COS;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Common;
using PdfBox.Net.PDModel.Graphics;
using PdfBox.Net.PDModel.Graphics.Color;
using PdfBox.Net.PDModel.Graphics.Form;
using PdfBox.Net.PDModel.Graphics.State;
using PdfBox.Net.PDModel.Resources;
using PdfBox.Net.Rendering;
using PdfBox.Net.Util;

namespace PdfBox.Net.Tests;

public class Issue906IsolatedCmykCoverageTest
{
    // All three objects share this filled X. Fractional vertices force partially
    // covered edge pixels at both tested resolutions, without depending on fonts.
    private const string Cross = "5.25 5.75 m 9.25 1.75 l 16.25 8.75 l " +
        "23.25 1.75 l 27.25 5.75 l 20.25 12.75 l 27.25 19.75 l " +
        "23.25 23.75 l 16.25 16.75 l 9.25 23.75 l 5.25 19.75 l " +
        "12.25 12.75 l h f\n";
    private const string OrangeBackdrop = "0 0.5 1 0 k 0 0 32 32 re f\n";

    [Theory]
    [InlineData(BlendMode.HUE, 0.4f, 0.2f)]
    [InlineData(BlendMode.SATURATION, 0.4f, 0.2f)]
    [InlineData(BlendMode.COLOR, 0.4f, 0.2f)]
    [InlineData(BlendMode.LUMINOSITY, 0.6f, 0.5f)]
    public void NonseparableBlackUsesTheBlendOnlyWhereColorsOverlap(
        BlendMode mode, float halfBackdropBlack, float opaqueBackdropBlack)
    {
        float[] source = [0.1f, 0.3f, 0.5f, 0.8f];
        float[] backdrop = [0.4f, 0.6f, 0.2f, 0.2f];
        float[] result = new float[4];
        BlendComposite composite = BlendComposite.GetInstance(mode, 0.5f);

        float alpha = composite.ComposeIsolatedCmyk(source, 1f, backdrop, 0f, result);
        Assert.Equal(0.5f, alpha);
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(source[i], result[i], 6);
        }

        // With both alphas at 0.5, source-only, backdrop-only and overlap
        // each contribute one third of the resulting straight color.
        alpha = composite.ComposeIsolatedCmyk(source, 1f, backdrop, 0.5f, result);
        Assert.Equal(0.75f, alpha);
        Assert.Equal(halfBackdropBlack, result[3], 6);

        alpha = composite.ComposeIsolatedCmyk(source, 1f, backdrop, 1f, result);
        Assert.Equal(1f, alpha);
        Assert.Equal(opaqueBackdropBlack, result[3], 6);

        // The generic component path does not guarantee that K represents
        // the original source ink. It must retain the backdrop channel.
        composite.Compose(source, 1f, backdrop, 1f, result, subtractive: true);
        Assert.Equal(backdrop[3], result[3]);
    }

    [Theory]
    [InlineData(BlendMode.HUE)]
    [InlineData(BlendMode.SATURATION)]
    [InlineData(BlendMode.COLOR)]
    [InlineData(BlendMode.LUMINOSITY)]
    public void IsolatedStrokeKeepsBlackOnTransparentPortionsOfTheGroup(BlendMode mode)
    {
        const string ink = "0.27 0.28 0.28 0.05";
        const string background = ink + " k 0 0 32 32 re f\n";
        PDResources resources = new();
        PDExtendedGraphicsState blend = new();
        blend.SetBlendMode(mode);
        resources.Put(COSName.GetPDFName("Blend"), blend);
        resources.Put(COSName.GetPDFName("Stroke"),
            CreateGroup(ink + " K 1.25 w 4.5 6 m 26 20 l S\n", isolated: false));

        PDResources parentResources = new();
        parentResources.Put(COSName.GetPDFName("Restore"),
            CreateGroup("/Blend gs /Stroke Do\n", isolated: true, resources));
        using PDDocument actualDocument = CreateSwatch(background + "/Restore Do\n", parentResources);
        using PDDocument expectedDocument = CreateSwatch(background, parentResources);
        using BufferedImage actual = new PDFRenderer(actualDocument).RenderImage(0, 2f, ImageType.RGB);
        using BufferedImage expected = new PDFRenderer(expectedDocument).RenderImage(0, 2f, ImageType.RGB);

        AssertImagesEqual(expected, actual, tolerance: 1);
    }

    [Fact]
    public void NonisolatedLuminositySourceRetainsExistingBackdropBlack()
    {
        const string background = "0 0 0 0.25 k 0 0 32 32 re f\n";
        PDResources resources = new();
        PDExtendedGraphicsState blend = new();
        blend.SetBlendMode(BlendMode.LUMINOSITY);
        resources.Put(COSName.GetPDFName("Blend"), blend);
        resources.Put(COSName.GetPDFName("Source"), CreateGroup("0 0 0 0.8 k\n" + Cross, isolated: false));

        using PDDocument actualDocument = CreateSwatch(background + "/Blend gs /Source Do\n", resources);
        using PDDocument expectedDocument = CreateSwatch(background, resources);
        using BufferedImage actual = new PDFRenderer(actualDocument).RenderImage(0, 2f, ImageType.RGB);
        using BufferedImage expected = new PDFRenderer(expectedDocument).RenderImage(0, 2f, ImageType.RGB);

        AssertImagesEqual(expected, actual, tolerance: 1);
    }

    [Theory]
    [InlineData("Darken", 1f)]
    [InlineData("Darken", 2f)]
    [InlineData("Multiply", 1f)]
    [InlineData("Multiply", 2f)]
    public void NestedBlendRestoresBothCrossInteriorAndEveryAntialiasedEdge(string mode, float scale)
    {
        using PDDocument actualDocument = CreateDocument(mode, earlyCross: true, restoreCross: true);
        using PDDocument expectedDocument = CreateDocument(mode, earlyCross: false, restoreCross: false);
        using PDDocument controlDocument = CreateDocument(mode, earlyCross: true, restoreCross: false);
        using BufferedImage actual = new PDFRenderer(actualDocument).RenderImage(0, scale, ImageType.RGB);
        using BufferedImage expected = new PDFRenderer(expectedDocument).RenderImage(0, scale, ImageType.RGB);
        using BufferedImage control = new PDFRenderer(controlDocument).RenderImage(0, scale, ImageType.RGB);

        // In subtractive components, both Darken and Multiply combine disjoint
        // yellow (0,0,1,0) and magenta (0,.5,0,0) into backdrop (0,.5,1,0).
        // The isolated child replaces the earlier black X, including each covered
        // portion of an edge pixel. Uncovered portions already have that color.
        int darkPixels = 0;
        int partiallyCoveredPixels = 0;
        for (int y = (int)(8 * scale); y < (int)(40 * scale); y++)
        {
            for (int x = (int)(8 * scale); x < (int)(40 * scale); x++)
            {
                int red = (control.GetRgb(x, y) >> 16) & 255;
                int expectedRed = (expected.GetRgb(x, y) >> 16) & 255;
                if (red < 10) darkPixels++;
                if (red > 10 && red < expectedRed - 10) partiallyCoveredPixels++;
            }
        }
        Assert.True(darkPixels > 20, "The control must contain a visible, fully covered black X.");
        Assert.True(partiallyCoveredPixels > 10, "The control must exercise antialiased edge coverage.");
        AssertImagesEqual(expected, actual, tolerance: 2);
    }

    [Theory]
    [InlineData(0f, "0 0 0 1")]
    [InlineData(0.5f, "0 0.25 0.5 0.5")]
    public void NestedGroupOpacityIsPreservedWhenRestoringTheCross(float opacity, string expectedCrossColor)
    {
        using PDDocument actualDocument = CreateDocument("Darken", earlyCross: true, restoreCross: true, opacity);
        using PDDocument expectedDocument = CreateDocument("Darken", earlyCross: false, restoreCross: false,
            expectedCrossColor: expectedCrossColor);
        using BufferedImage actual = new PDFRenderer(actualDocument).RenderImage(0, 1f, ImageType.RGB);
        using BufferedImage expected = new PDFRenderer(expectedDocument).RenderImage(0, 1f, ImageType.RGB);

        // Full-coverage center: normal composition with opacity a gives
        // a*(0,.5,1,0) + (1-a)*(0,0,0,1). Opacity zero must keep the black mark.
        AssertPixelEqual(expected.GetRgb(24, 27), actual.GetRgb(24, 27), 2, 24, 27);
        AssertPixelEqual(expected.GetRgb(10, 10), actual.GetRgb(10, 10), 2, 10, 10);
    }

    [Theory]
    [InlineData(0.125f, 1.5f)]
    [InlineData(0.73f, 1f)]
    [InlineData(0.33f, 2f)]
    [InlineData(-0.7f, 3f)]
    public void CoincidentEdgesRestoreButShiftedGeometryLeavesVisibleInk(float x, float scale)
    {
        string offset = FormattableString.Invariant($"1 0 0 1 {x} 0.368 cm\n");
        string[] shapes =
        [
            Cross,
            "7.1 6.7 m 20.3 25.3 l 22.8 4.9 l h f\n",
            "6 6 m 7 10 26 20 20 6 c h f\n",
            "4.5 6 m 26 20 l 1.3 w S\n"
        ];

        foreach (string shape in shapes)
        {
            using PDDocument exact = CreateDocument("Multiply", true, true, shape: shape, transform: offset);
            using PDDocument moved = CreateDocument("Multiply", true, true, shape: shape,
                transform: offset, restoreTransform: "1 0 0 1 2 0 cm");
            using BufferedImage clean = new PDFRenderer(exact).RenderImage(0, scale, ImageType.RGB);
            using BufferedImage shifted = new PDFRenderer(moved).RenderImage(0, scale, ImageType.RGB);

            // The orange backdrop has full red. Only the early black shape
            // can reduce it, and only where the restoring group misses it.
            int exactError = 0;
            int shiftedError = 0;
            for (int row = (int)(10 * scale); row < 38 * scale; row++)
            {
                for (int col = (int)(10 * scale); col < 38 * scale; col++)
                {
                    exactError = Math.Max(exactError, 255 - ((clean.GetRgb(col, row) >> 16) & 255));
                    shiftedError = Math.Max(shiftedError, 255 - ((shifted.GetRgb(col, row) >> 16) & 255));
                }
            }
            Assert.True(exactError <= 2, $"Unexpected edge for {shape}, red error {exactError}.");
            Assert.True(shiftedError > 45, $"Missing ink after shifting {shape}, red error {shiftedError}.");
        }
    }

    private static PDDocument CreateDocument(string mode, bool earlyCross, bool restoreCross,
        float opacity = 1, string? expectedCrossColor = null, string shape = Cross,
        string transform = "", string restoreTransform = "")
    {
        PDResources restoreResources = new();
        PDExtendedGraphicsState blend = new();
        blend.SetBlendMode(mode == "Darken" ? BlendMode.DARKEN : BlendMode.MULTIPLY);
        restoreResources.Put(COSName.GetPDFName("Blend"), blend);
        restoreResources.Put(COSName.GetPDFName("Yellow"), CreateGroup("0 0 1 0 k 0 0 1 0 K\n" + shape, isolated: false));
        restoreResources.Put(COSName.GetPDFName("Magenta"), CreateGroup("0 0.5 0 0 k 0 0.5 0 0 K\n" + shape, isolated: false));
        PDTransparencyGroup restore = CreateGroup("/Blend gs /Yellow Do /Magenta Do\n", isolated: true, restoreResources);

        PDResources parentResources = new();
        parentResources.Put(COSName.GetPDFName("Early"), CreateGroup("0 0 0 1 k 0 0 0 1 K\n" + shape, isolated: true));
        parentResources.Put(COSName.GetPDFName("Restore"), restore);
        PDExtendedGraphicsState groupOpacity = new();
        groupOpacity.SetNonStrokingAlphaConstant(opacity);
        parentResources.Put(COSName.GetPDFName("Opacity"), groupOpacity);
        string content = OrangeBackdrop + transform;
        if (earlyCross) content += "/Early Do\n";
        if (restoreCross) content += "q " + restoreTransform + " /Opacity gs /Restore Do Q\n";
        if (expectedCrossColor is not null) content += expectedCrossColor + " k\n" + Cross;
        return CreateSwatch(content, parentResources);
    }

    private static PDDocument CreateSwatch(string content, PDResources parentResources)
    {
        PDTransparencyGroup parent = CreateGroup(content, isolated: true, parentResources);
        parent.SetMatrix(new Matrix(1, 0, 0, 1, 8, 8));

        PDDocument document = new();
        PDPage page = new(new PDRectangle(48, 48));
        document.AddPage(page);
        PDResources pageResources = new();
        pageResources.Put(COSName.GetPDFName("Swatch"), parent);
        page.SetResources(pageResources);
        ((COSDictionary)page.GetCOSObject()).SetItem(COSName.CONTENTS, CreateStream("/Swatch Do\n"));
        return document;
    }

    private static PDTransparencyGroup CreateGroup(string content, bool isolated, PDResources? resources = null)
    {
        PDTransparencyGroup group = new(CreateStream(content));
        group.SetBBox(new PDRectangle(32, 32));
        PDTransparencyGroupAttributes attributes = new();
        attributes.GetCOSObject().SetBoolean(COSName.GetPDFName("I"), isolated);
        attributes.GetCOSObject().SetBoolean(COSName.K, false);
        attributes.GetCOSObject().SetItem(COSName.CS, PDDeviceCMYK.Instance.GetCOSObject());
        group.SetGroup(attributes);
        group.SetResources(resources ?? new PDResources());
        return group;
    }

    private static COSStream CreateStream(string content)
    {
        COSStream stream = new();
        using Stream output = stream.CreateOutputStream();
        output.Write(Encoding.ASCII.GetBytes(content));
        return stream;
    }

    private static void AssertImagesEqual(BufferedImage expected, BufferedImage actual, int tolerance)
    {
        Assert.Equal(expected.Width, actual.Width);
        Assert.Equal(expected.Height, actual.Height);
        for (int y = 0; y < expected.Height; y++)
        {
            for (int x = 0; x < expected.Width; x++)
            {
                AssertPixelEqual(expected.GetRgb(x, y), actual.GetRgb(x, y), tolerance, x, y);
            }
        }
    }

    private static void AssertPixelEqual(int expected, int actual, int tolerance, int x, int y)
    {
        int redError = Math.Abs(((expected >> 16) & 255) - ((actual >> 16) & 255));
        int greenError = Math.Abs(((expected >> 8) & 255) - ((actual >> 8) & 255));
        int blueError = Math.Abs((expected & 255) - (actual & 255));
        Assert.True(Math.Max(redError, Math.Max(greenError, blueError)) <= tolerance,
            $"Pixel ({x},{y}) should be #{expected:X8}, got #{actual:X8}.");
    }
}
