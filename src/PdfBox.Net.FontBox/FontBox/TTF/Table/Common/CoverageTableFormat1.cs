/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: fontbox/src/main/java/org/apache/fontbox/ttf/table/common/CoverageTableFormat1.java
 * PDFBOX_SOURCE_COMMIT: 7e9effef313cb0ff091e741d7d4aa58c3b1ecdbf
 * PORT_MODE: mechanical
 * PORT_LAST_SYNC_COMMIT: ef2191b0a027c49f663ac266609e041b39e43889
 */

/* Licensed to the Apache Software Foundation (ASF) under one or more contributor license agreements. See the NOTICE file distributed with this work for additional information regarding copyright ownership. The ASF licenses this file to You under the Apache License, Version 2.0 (the "License"); you may not use this file except in compliance with the License. You may obtain a copy of the License at http://www.apache.org/licenses/LICENSE-2.0 Unless required by applicable law or agreed to in writing, software distributed under the License is distributed on an "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied. See the License for the specific language governing permissions and limitations under the License. */

namespace PdfBox.Net.FontBox.TTF.Table.Common;

public class CoverageTableFormat1(int coverageFormat, int[] glyphArray) : CoverageTable(coverageFormat)
{
    public virtual int[] GlyphArray { get; } = glyphArray;

    public override int GetCoverageIndex(int gid) => Array.BinarySearch(GlyphArray, gid);
    public override int GetGlyphId(int index) => GlyphArray[index];
    public override int GetSize() => GlyphArray.Length;
    public int[] GetGlyphArray() => GlyphArray;
    public override string ToString() => $"CoverageTableFormat1[coverageFormat={GetCoverageFormat()},glyphArray={string.Join(", ", GlyphArray)}]";
}
