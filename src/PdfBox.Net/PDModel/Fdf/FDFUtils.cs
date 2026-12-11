/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/fdf/FDFUtils.java
 * PDFBOX_SOURCE_COMMIT: ef2191b0a027c49f663ac266609e041b39e43889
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

using System.Buffers;
using System.Globalization;
using System.Text;

namespace PdfBox.Net.PDModel.Fdf;

public static class FDFUtils
{
    private static ILogger LOG => PdfBoxLogging.LoggerFactory.CreateLogger(typeof(FDFUtils).FullName!);

    /// <summary>Escapes XML 1.0 characters and replaces invalid input with U+FFFD.</summary>
    internal static string EscapeXML10(string input)
    {
        StringBuilder escapedXml = new();
        int invalidCount = 0;
        ReadOnlySpan<char> remaining = input.AsSpan();
        while (!remaining.IsEmpty)
        {
            OperationStatus status = Rune.DecodeFromUtf16(remaining, out Rune rune, out int consumed);
            if (status != OperationStatus.Done || !IsValidXml10Char(rune.Value))
            {
                invalidCount++;
                escapedXml.Append('\uFFFD');
                remaining = remaining[Math.Max(consumed, 1)..];
                continue;
            }

            switch (rune.Value)
            {
                case '<': escapedXml.Append("&lt;"); break;
                case '>': escapedXml.Append("&gt;"); break;
                case '"': escapedXml.Append("&quot;"); break;
                case '&': escapedXml.Append("&amp;"); break;
                case '\'': escapedXml.Append("&apos;"); break;
                default:
                    if (rune.Value > 0x7e)
                    {
                        escapedXml.Append("&#").Append(rune.Value.ToString(CultureInfo.InvariantCulture)).Append(';');
                    }
                    else
                    {
                        escapedXml.Append((char)rune.Value);
                    }
                    break;
            }

            remaining = remaining[consumed..];
        }

        if (invalidCount > 0)
        {
            LOG.LogInformation("Replaced {InvalidCount} characters invalid in XML 1.0 with U+FFFD", invalidCount);
        }

        return escapedXml.ToString();
    }

    private static bool IsValidXml10Char(int value)
    {
        return value is 0x9 or 0xA or 0xD or >= 0x20 and <= 0xD7FF or >= 0xE000 and <= 0xFFFD or >= 0x10000 and <= 0x10FFFF;
    }
}
