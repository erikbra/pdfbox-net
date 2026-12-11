// PDFBOX_SOURCE_PATH: examples/src/test/java/org/apache/pdfbox/examples/util/TestPDFHighlighter.java
// PDFBOX_SOURCE_COMMIT: 96fb60d0b2ed7bd5dd216b3d9e9c74954c1a3721
// PORT_MODE: native-test
// PORT_LAST_SYNC_COMMIT: ef2191b0a027c49f663ac266609e041b39e43889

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


using PdfBox.Net.Examples.Util;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Font;

namespace PdfBox.Net.Examples.Tests.Util;

public class TestPDFHighlighter
{
    [Fact]
    public void WordsMatchLiteralTextIgnoringCase()
    {
        using PDDocument document = new();
        PDPage page = new();
        document.AddPage(page);
        using (PDPageContentStream content = new(document, page))
        {
            content.BeginText();
            content.SetFont(new PDType1Font(PDType1Font.FontName.HELVETICA), 10);
            content.NewLineAtOffset(20, 700);
            content.ShowText("Hello C++ abc a.c");
            content.EndText();
        }

        using StringWriter output = new();
        new PDFHighlighter().GenerateXMLHighlight(document, ["hELLO", "c++", "a.c", "[abc"], output);

        string[] locations = output.ToString().Split('\n')
            .Select(static line => line.Trim())
            .Where(static line => line.StartsWith("<loc", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(["<loc pg=0 pos=0 len=5>", "<loc pg=0 pos=6 len=3>", "<loc pg=0 pos=14 len=3>"], locations);
    }
}
