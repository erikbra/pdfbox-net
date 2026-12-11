/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: tools/src/main/java/org/apache/pdfbox/tools/PDFText2Markdown.java
 * PDFBOX_SOURCE_COMMIT: ccd281cfecedcc0ad39709bece5e67b19a54e8db
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: ef2191b0a027c49f663ac266609e041b39e43889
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


namespace PdfBox.Net.Tools;

public static class PDFText2Markdown
{
    public static string ConvertText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        int fenceLength = 3;
        int backticks = 0;
        foreach (char character in text)
        {
            backticks = character == '`' ? backticks + 1 : 0;
            fenceLength = Math.Max(fenceLength, backticks + 1);
        }

        string fence = new('`', fenceLength);
        string separator = text.Length == 0 || text.EndsWith('\n') ? string.Empty : "\n";
        return $"{fence}text\n{text}{separator}{fence}\n";
    }

    public static void ConvertFile(string inputPath, string outputPath, string? password = null)
    {
        string text = ExtractText.GetText(inputPath, password);
        File.WriteAllText(outputPath, ConvertText(text));
    }
}
