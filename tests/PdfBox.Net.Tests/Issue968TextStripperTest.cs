/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/test/java/org/apache/pdfbox/text/TestTextStripper.java
 * PDFBOX_SOURCE_COMMIT: 90275c4c8adc779dca4cde73c1fd50fbd288d48e
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: 90275c4c8adc779dca4cde73c1fd50fbd288d48e
 */

/*
 * Licensed to the Apache Software Foundation (ASF) under one or more
 * contributor license agreements.  See the NOTICE file distributed with
 * this work for additional information regarding copyright ownership.
 * The ASF licenses this file to You under the Apache License, Version 2.0
 * (the "License"); you may not use this file except in compliance with
 * the License.  You may obtain a copy of the License at
 *
 *      http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using PdfBox.Net.COS;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Common;
using PdfBox.Net.PDModel.DocumentInterchange.MarkedContent;
using PdfBox.Net.PDModel.Font;
using PdfBox.Net.PDModel.Interactive.PageNavigation;
using PdfBox.Net.Text;
using PdfBox.Net.Util;

namespace PdfBox.Net.Tests;

public class Issue968TextStripperTest
{
    [Fact]
    public void OutermostActualTextReplacesTextInNestedMarkedContent()
    {
        using PDDocument document = new();
        PDPage page = new();
        document.AddPage(page);
        COSName span = COSName.GetPDFName("Span");
        COSName actualText = COSName.GetPDFName("ActualText");
        COSDictionary outer = new();
        outer.SetString(actualText, "ou\u00adter");
        COSDictionary inner = new();
        inner.SetString(actualText, "inner");

        using (PDPageContentStream content = new(document, page))
        {
            content.BeginText();
            content.SetFont(new PDType1Font(PDType1Font.FontName.HELVETICA), 12);
            content.BeginMarkedContent(span, PDPropertyList.Create(outer));
            content.BeginMarkedContent(span, PDPropertyList.Create(new COSDictionary()));
            content.ShowText("first");
            content.EndMarkedContent();
            content.BeginMarkedContent(span, PDPropertyList.Create(inner));
            content.ShowText("second");
            content.EndMarkedContent();
            content.ShowText("third");
            content.EndMarkedContent();
            content.ShowText("last");
            content.EndText();
        }

        string result = new PDFTextStripper().GetText(document).Trim();

        Assert.Equal("outerlast", result);
    }

    [Theory]
    [InlineData(0, 250, 600, 250, 100)]
    [InlineData(90, 40, 350, 450, 350)]
    [InlineData(180, 250, 100, 250, 600)]
    [InlineData(270, 450, 350, 40, 350)]
    public void BeadDividesArticlesOnCroppedAndRotatedPages(
        int rotation, float beforeX, float beforeY, float afterX, float afterY)
    {
        using PDDocument document = new();
        PDPage page = new(new PDRectangle(600, 800))
        {
            CropBox = new PDRectangle(20, 10, 560, 700),
            Rotation = rotation
        };
        PDThreadBead bead = new();
        bead.SetRectangle(new PDRectangle(200, 300, 200, 100));
        page.SetThreadBeads([bead]);
        document.AddPage(page);
        PDFont font = new PDType1Font(PDType1Font.FontName.HELVETICA);
        using (PDPageContentStream content = new(document, page))
        {
            foreach ((string label, float x, float y) in new (string, float, float)[]
            {
                ("BEFORE", beforeX, beforeY),
                ("IN", 250, 350),
                ("AFTER", afterX, afterY)
            })
            {
                content.BeginText();
                content.SetFont(font, 12);
                content.SetTextMatrix(Matrix.GetRotateInstance(Math.PI * rotation / 180, x, y));
                content.ShowText(label);
                content.EndText();
            }
        }

        PDFTextStripper stripper = new();
        stripper.SetLineSeparator("\n");
        stripper.SetPageEnd("\n");
        stripper.SetArticleStart("[");
        stripper.SetArticleEnd("]");

        Assert.Equal("[BEFORE][IN][AFTER]\n", stripper.GetText(document));
    }

    [Fact]
    public void RightToLeftTextPreservesSupplementaryCharacters()
    {
        using PDDocument document = new();
        PDPage page = new();
        document.AddPage(page);
        COSStream unicode = document.GetDocument().CreateCOSStream();
        using (Stream stream = unicode.CreateOutputStream())
        {
            stream.Write("""
                /CIDInit /ProcSet findresource begin
                12 dict begin
                begincmap
                /CMapName /Test def
                1 begincodespacerange
                <00> <FF>
                endcodespacerange
                3 beginbfchar
                <61> <05D0>
                <62> <D83DDE00>
                <63> <05D1>
                endbfchar
                endcmap
                CMapName currentdict /CMap defineresource pop
                end
                end
                """u8);
        }

        COSDictionary dictionary = new();
        dictionary.SetItem(COSName.TYPE, COSName.GetPDFName("Font"));
        dictionary.SetItem(COSName.SUBTYPE, COSName.GetPDFName("Type1"));
        dictionary.SetItem(COSName.GetPDFName("BaseFont"), COSName.GetPDFName("Helvetica"));
        dictionary.SetItem(COSName.GetPDFName("ToUnicode"), unicode);
        PDType1Font font = new(dictionary);
        Assert.Equal("😀", font.ToUnicode('b'));

        using (PDPageContentStream content = new(document, page))
        {
            content.BeginText();
            content.SetFont(font, 12);
            content.NewLineAtOffset(50, 700);
            content.ShowText("abc");
            content.EndText();
        }

        Assert.Equal("ב😀א", new PDFTextStripper().GetText(document).Trim());
    }
}
