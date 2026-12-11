/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: fontbox/src/main/java/org/apache/fontbox/ttf/table/common/CoverageTableFormat2.java
 * PDFBOX_SOURCE_COMMIT: 7e9effef313cb0ff091e741d7d4aa58c3b1ecdbf
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: facfdc392c3da773eccd878bcd23128d826bf9cb
 */

/* Licensed to the Apache Software Foundation (ASF) under one or more contributor license agreements. See the NOTICE file distributed with this work for additional information regarding copyright ownership. The ASF licenses this file to You under the Apache License, Version 2.0 (the "License"); you may not use this file except in compliance with the License. You may obtain a copy of the License at http://www.apache.org/licenses/LICENSE-2.0 Unless required by applicable law or agreed to in writing, software distributed under the License is distributed on an "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied. See the License for the specific language governing permissions and limitations under the License. */

namespace PdfBox.Net.FontBox.TTF.Table.Common;

public class CoverageTableFormat2 : CoverageTableFormat1
{
    // Coverage indices are positions in the concatenation of the ranges.
    private readonly int[] _startGlyphIds;
    private readonly int[] _endGlyphIds;
    private readonly int[] _startIndices;
    private readonly int _size;
    private readonly bool _sorted;

    public CoverageTableFormat2(int coverageFormat, RangeRecord[] rangeRecords) : base(coverageFormat, [])
    {
        RangeRecords = rangeRecords;
        _startGlyphIds = new int[rangeRecords.Length];
        _endGlyphIds = new int[rangeRecords.Length];
        _startIndices = new int[rangeRecords.Length];
        int count = 0;
        int index = 0;
        bool sorted = true;
        foreach (RangeRecord range in rangeRecords)
        {
            int start = range.GetStartGlyphID();
            int end = range.GetEndGlyphID();
            long nextIndex = (long)index + end - start + 1;
            if (end < start || nextIndex > int.MaxValue)
            {
                continue;
            }
            if (count > 0 && start <= _endGlyphIds[count - 1])
            {
                sorted = false;
            }
            _startGlyphIds[count] = start;
            _endGlyphIds[count] = end;
            _startIndices[count] = index;
            index = (int)nextIndex;
            count++;
        }
        Array.Resize(ref _startGlyphIds, count);
        Array.Resize(ref _endGlyphIds, count);
        Array.Resize(ref _startIndices, count);
        _size = index;
        _sorted = sorted;
    }

    public RangeRecord[] RangeRecords { get; }
    public RangeRecord[] GetRangeRecords() => RangeRecords;

    public override int GetCoverageIndex(int gid)
    {
        if (_sorted)
        {
            int range = FindRange(_startGlyphIds, gid);
            return range >= 0 && gid <= _endGlyphIds[range]
                ? _startIndices[range] + (gid - _startGlyphIds[range])
                : -1;
        }

        for (int range = 0; range < _startGlyphIds.Length; range++)
        {
            if (gid >= _startGlyphIds[range] && gid <= _endGlyphIds[range])
            {
                return _startIndices[range] + (gid - _startGlyphIds[range]);
            }
        }
        return -1;
    }

    public override int GetGlyphId(int index)
    {
        if ((uint)index >= (uint)_size)
        {
            throw new IndexOutOfRangeException($"Invalid coverage index {index}");
        }
        int range = FindRange(_startIndices, index);
        return _startGlyphIds[range] + (index - _startIndices[range]);
    }

    public override int GetSize() => _size;

    /// <summary>
    /// Returns the glyph IDs of all ranges as a newly created array.
    /// </summary>
    public override int[] GlyphArray
    {
        get
        {
            int[] glyphs = new int[_size];
            for (int range = 0; range < _startGlyphIds.Length; range++)
            {
                int count = _endGlyphIds[range] - _startGlyphIds[range] + 1;
                for (int i = 0; i < count; i++)
                {
                    glyphs[_startIndices[range] + i] = _startGlyphIds[range] + i;
                }
            }
            return glyphs;
        }
    }

    private static int FindRange(int[] starts, int value)
    {
        int range = Array.BinarySearch(starts, value);
        return range < 0 ? ~range - 1 : range;
    }

    public override string ToString() => $"CoverageTableFormat2[coverageFormat={GetCoverageFormat()}]";
}
