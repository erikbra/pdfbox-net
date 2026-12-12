/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 *
 * Adapted from Apache PDFBox tests for PDFStreamParser token parsing behavior.
 * PDFBOX_SOURCE_PATH: pdfbox/src/test/java/org/apache/pdfbox/pdfparser/PDFStreamParserTest.java
 * PDFBOX_SOURCE_COMMIT: 0ac5846eaa8939be39807c4a33b21fd7490d7dba
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: 0ac5846eaa8939be39807c4a33b21fd7490d7dba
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
using PdfBox.Net.ContentStream;
using PdfBox.Net.ContentStream.Operator;
using PdfBox.Net.COS;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Common;
using PdfBox.Net.PdfParser;
using PdfBox.Net.PdfWriter;
using Xunit;

namespace PdfBox.Net.Tests;

public class PDFStreamParserTest
{
    /// <summary>PDFBOX-6412: Test EI at the end of a partial content stream.</summary>
    [Fact]
    public void TestPDFBox6412()
    {
        using PDDocument document = new();
        PDPage page = new();
        using MemoryStream first = new("BI\n/W 90 /H 20 /BPC 1 /CS /G ID\n12345EI"u8.ToArray());
        page.SetContents([new PDStream(document, first), new PDStream(document, Stream.Null)]);

        using Stream contents = ((PDContentStream)page).GetContents()!;
        Operator image = Assert.IsType<Operator>(Assert.Single(new PDFStreamParser(contents).Parse()));
        Assert.Equal(OperatorName.BEGIN_INLINE_IMAGE, image.GetName());
        Assert.Equal(4, image.GetImageParameters()!.Size());
        Assert.Equal("12345"u8.ToArray(), image.GetImageData());
    }

    private sealed class SequentialStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }

    [Fact]
    public void InlineImageEndRetainsFollowingTokensOnSequentialInput()
    {
        using SequentialStream contents = new("BI ID\n12345EI Q"u8.ToArray());
        List<object> tokens = PDFStreamParser.ParseTokens(contents);
        Assert.Collection(tokens,
            image => Assert.Equal("12345"u8.ToArray(), Assert.IsType<Operator>(image).GetImageData()),
            next => Assert.Equal("Q", Assert.IsType<Operator>(next).GetName()));
    }

    [Theory]
    [InlineData("12EI5EI", "12EI5", null)]
    [InlineData("12EI5EI Q", "12EI5", "Q")]
    [InlineData("12EI5E", "12EI5E", null)]
    [InlineData("12EI \u0001abcEI EMC", "12EI \u0001abc", "EMC")]
    public void InlineImageEndPreservesSamplesAndFollowingOperators(string data, string expected, string? next)
    {
        using MemoryStream contents = new(Encoding.Latin1.GetBytes("BI ID\n" + data));
        PDFStreamParser parser = new(contents);
        Operator image = Assert.IsType<Operator>(parser.ParseNextToken());
        Assert.Equal(Encoding.Latin1.GetBytes(expected), image.GetImageData());
        if (next is not null)
        {
            Assert.Equal(next, Assert.IsType<Operator>(parser.ParseNextToken()).GetName());
        }
        Assert.Null(parser.ParseNextToken());
    }

    [Fact]
    public void ParseTokensParsesOperandsAndOperator()
    {
        using MemoryStream input = new(Encoding.Latin1.GetBytes("1 /Type q\n"));

        PDFStreamParser parser = new(input);
        IList<object> tokens = parser.ParseTokens();

        Assert.Equal(3, tokens.Count);
        Assert.Equal(1, Assert.IsType<COSInteger>(tokens[0]).IntValue());
        Assert.Equal(COSName.TYPE, Assert.IsType<COSName>(tokens[1]));
        Assert.Equal(OperatorName.SAVE, Assert.IsType<Operator>(tokens[2]).GetName());
    }

    [Fact]
    public void JavaCompatibilityMethodsDelegateToTokenParser()
    {
        using MemoryStream input = new(Encoding.Latin1.GetBytes("1 q\n"));

        PDFStreamParser parser = new(input);

        Assert.Equal(1, Assert.IsType<COSInteger>(parser.ParseNextToken()).IntValue());
        Assert.Equal(OperatorName.SAVE, Assert.IsType<Operator>(parser.ParseNextToken()).GetName());
        Assert.Null(parser.ParseNextToken());
    }

    [Fact]
    public void ParseInstanceMethodReturnsAllTokens()
    {
        using MemoryStream input = new(Encoding.Latin1.GetBytes("1 /Type q\n"));

        PDFStreamParser parser = new(input);
        List<object> tokens = parser.Parse();

        Assert.Equal(3, tokens.Count);
    }

    [Fact]
    public void ParseTokensStaticReturnsList()
    {
        using MemoryStream input = new(Encoding.Latin1.GetBytes("1 /Type q\n"));

        List<object> tokens = PDFStreamParser.ParseTokens(input);

        Assert.Equal(3, tokens.Count);
        tokens.RemoveAt(0);
        Assert.Equal(2, tokens.Count);
    }

    [Fact]
    public void ParseTokensParsesInlineImageOperator()
    {
        using MemoryStream input = new();
        ContentStreamWriter writer = new(input);

        Operator inlineImage = Operator.GetOperator(OperatorName.BEGIN_INLINE_IMAGE);
        COSDictionary parameters = new();
        parameters.SetInt(COSName.GetPDFName("W"), 1);
        inlineImage.SetImageParameters(parameters);
        inlineImage.SetImageData([1, 2, 3]);

        writer.WriteToken(inlineImage);
        input.Position = 0;

        PDFStreamParser parser = new(input);
        IList<object> tokens = parser.ParseTokens();

        Operator parsed = Assert.IsType<Operator>(Assert.Single(tokens));
        Assert.Equal(OperatorName.BEGIN_INLINE_IMAGE, parsed.GetName());
        Assert.Equal(1, parsed.GetImageParameters()!.GetInt(COSName.GetPDFName("W")));
        Assert.Equal(new byte[] { 1, 2, 3 }, parsed.GetImageData());
    }
}
