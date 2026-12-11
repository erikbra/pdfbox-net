/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/test/java/org/apache/pdfbox/text/PDFMarkedContentExtractorTest.java
 * PDFBOX_SOURCE_COMMIT: a691def8b22896e8f1da490dc7ea4ab57b3459a4
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: facfdc392c3da773eccd878bcd23128d826bf9cb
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

using System.Text;
using PdfBox.Net.COS;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.DocumentInterchange.MarkedContent;
using PdfBox.Net.PDModel.Font;
using PdfBox.Net.Text;

namespace PdfBox.Net.Tests;

/// <summary>
/// Regression tests for <see cref="PDFMarkedContentExtractor"/>.
/// </summary>
public class PDFMarkedContentExtractorTest
{
    /// <summary>
    /// Text at the same position on consecutive pages is preserved when reusing an extractor.
    /// </summary>
    [Fact]
    public void SameTextOnSeveralPagesWithReusedInstance()
    {
        using PDDocument document = new();
        AddPage(document, "Header", closeMarkedContent: true);
        AddPage(document, "Header", closeMarkedContent: true);

        PDFMarkedContentExtractor extractor = new();
        foreach (PDPage page in document.GetPages())
        {
            extractor.ProcessPage(page);
        }

        Assert.Collection(extractor.GetMarkedContents(),
            first => Assert.Equal("Header", GetText(first)),
            second => Assert.Equal("Header", GetText(second)));
    }

    /// <summary>
    /// Marked content left open on a page does not swallow the marked content of the next page.
    /// </summary>
    [Fact]
    public void UnclosedMarkedContentDoesNotSpanPages()
    {
        using PDDocument document = new();
        AddPage(document, "First", closeMarkedContent: false);
        AddPage(document, "Second", closeMarkedContent: true);

        PDFMarkedContentExtractor extractor = new();
        foreach (PDPage page in document.GetPages())
        {
            extractor.ProcessPage(page);
        }

        Assert.Collection(extractor.GetMarkedContents(),
            first => Assert.Equal("First", GetText(first)),
            second => Assert.Equal("Second", GetText(second)));
    }

    [Theory]
    [InlineData(true, "AAA")]
    [InlineData(false, "AAAA")]
    public void OnlyOverlappingTextOnTheSamePageIsSuppressed(bool suppress, string expected)
    {
        using PDDocument document = new();
        PDPage page = new();
        document.AddPage(page);
        using (PDPageContentStream content = new(document, page))
        {
            content.BeginMarkedContent(COSName.P, PDPropertyList.Create(new COSDictionary()));
            PDFont font = new PDType1Font(PDType1Font.FontName.HELVETICA);
            WriteText(content, font, "A", 100, 700);
            WriteText(content, font, "A", 100, 700);
            WriteText(content, font, "A", 100, 680);
            WriteText(content, font, "A", 130, 700);
            content.EndMarkedContent();
        }

        PDFMarkedContentExtractor extractor = new();
        extractor.SetSuppressDuplicateOverlappingText(suppress);
        extractor.ProcessPage(page);

        Assert.Equal(expected, GetText(Assert.Single(extractor.GetMarkedContents())));
    }

    private static void AddPage(PDDocument document, string text, bool closeMarkedContent)
    {
        PDPage page = new();
        document.AddPage(page);
        using PDPageContentStream content = new(document, page);
        content.BeginMarkedContent(COSName.P, PDPropertyList.Create(new COSDictionary()));
        WriteText(content, new PDType1Font(PDType1Font.FontName.HELVETICA), text, 100, 700);
        if (closeMarkedContent)
        {
            content.EndMarkedContent();
        }
    }

    private static void WriteText(PDPageContentStream content, PDFont font, string text, float x, float y)
    {
        content.BeginText();
        content.SetFont(font, 12);
        content.NewLineAtOffset(x, y);
        content.ShowText(text);
        content.EndText();
    }

    private static string GetText(PDMarkedContent markedContent)
    {
        StringBuilder text = new();
        foreach (object content in markedContent.GetContents())
        {
            if (content is TextPosition position)
            {
                text.Append(position.GetUnicode());
            }
            else if (content is PDMarkedContent nested)
            {
                text.Append(GetText(nested));
            }
        }
        return text.ToString();
    }
}
