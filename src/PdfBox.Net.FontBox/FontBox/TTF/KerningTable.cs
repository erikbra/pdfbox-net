/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: fontbox/src/main/java/org/apache/fontbox/ttf/KerningTable.java
 * PDFBOX_SOURCE_COMMIT: 7e9effef313cb0ff091e741d7d4aa58c3b1ecdbf
 * PORT_MODE: mechanical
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

using Microsoft.Extensions.Logging;
using PdfBox.Net.Logging;

namespace PdfBox.Net.FontBox.TTF;

public class KerningTable() : TTFTable(TAG)
{
    private static ILogger<KerningTable> LOG => PdfBoxLogging.CreateLogger<KerningTable>();

    public const string TAG = "kern";
    internal const int AppleVersion = 0x00010000;

    private KerningSubtable[]? subtables;

    internal override void Read(TrueTypeFont ttf, TTFDataStream data)
    {
        int version = data.ReadUnsignedShort();
        if (version != 0)
        {
            version = (version << 16) | data.ReadUnsignedShort();
        }

        int numSubtables = version switch
        {
            0 => LimitNumberOfSubtables(data.ReadUnsignedShort(), 4, 6),
            AppleVersion => LimitNumberOfSubtables(data.ReadUnsignedInt(), 8, 8),
            _ => 0
        };

        if (version is not 0 and not AppleVersion)
        {
            LOG.LogDebug("Skipped kerning table due to an unsupported kerning table version: {Version}",
                version);
        }

        if (numSubtables > 0)
        {
            subtables = new KerningSubtable[numSubtables];
            for (int i = 0; i < numSubtables; ++i)
            {
                KerningSubtable subtable = new();
                subtable.Read(data, version);
                subtables[i] = subtable;
            }
        }

        initialized = true;
    }

    private int LimitNumberOfSubtables(long declaredCount, int headerLength, int minimumSubtableLength)
    {
        long maximumCount = Math.Max(0L, ((long)Length - headerLength) / minimumSubtableLength);
        if (declaredCount > maximumCount)
        {
            LOG.LogWarning("The kerning table declares {Count} subtables, but has only space for {Maximum}",
                declaredCount, maximumCount);
        }
        return (int)Math.Min(declaredCount, maximumCount);
    }

    public KerningSubtable? GetHorizontalKerningSubtable() => GetHorizontalKerningSubtable(false);

    public KerningSubtable? GetHorizontalKerningSubtable(bool cross)
    {
        if (subtables != null)
        {
            foreach (KerningSubtable subtable in subtables)
            {
                if (subtable.IsHorizontalKerning(cross))
                {
                    return subtable;
                }
            }
        }

        return null;
    }
}
