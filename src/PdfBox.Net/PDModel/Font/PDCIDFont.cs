/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/font/PDCIDFont.java
 * PDFBOX_SOURCE_COMMIT: 10950c29006e36cfba48e74d4031784e31562cbf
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

using PdfBox.Net.COS;
using PdfBox.Net.Util.Geometry;
using PdfBox.Net.Util;

namespace PdfBox.Net.PDModel.Font;

public abstract partial class PDCIDFont : PDFont
{
    private static ILogger<PDCIDFont> LOG => PdfBoxLogging.CreateLogger<PDCIDFont>();

    private static readonly COSName WidthsKey = COSName.GetPDFName("Widths");
    private static readonly COSName WKey = COSName.GetPDFName("W");
    private static readonly COSName W2Key = COSName.GetPDFName("W2");
    private static readonly COSName DWKey = COSName.GetPDFName("DW");
    private static readonly COSName DW2Key = COSName.GetPDFName("DW2");
    private static readonly COSName CidSystemInfoKey = COSName.GetPDFName("CIDSystemInfo");
    private static readonly COSName FontDescriptorKey = COSName.GetPDFName("FontDescriptor");

    private readonly Dictionary<int, float> _widthsByCid = [];
    // Keep CID ranges compact. Individual widths take precedence over the first matching range.
    private readonly List<WidthRange> _widthRanges = [];
    private readonly Dictionary<int, float> _verticalDisplacementY = [];
    private readonly Dictionary<int, Vector> _positionVectors = [];
    private readonly List<VerticalDisplacementRange> _displacementRanges = [];
    private readonly float[] _dw2 = [880f, -1000f];
    private readonly PDFontDescriptor? _fontDescriptor;
    protected readonly float DefaultWidth;
    private float _averageWidth;

    protected PDCIDFont(COSDictionary fontDictionary)
        : this(fontDictionary, null)
    {
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="fontDictionary">The font dictionary according to the PDF specification.</param>
    /// <param name="resourceCache">Resource cache; may be <see langword="null"/>.</param>
    protected PDCIDFont(COSDictionary fontDictionary, ResourceCache? resourceCache)
        : base(fontDictionary)
    {
        DefaultWidth = fontDictionary.GetFloat(DWKey, 1000f);
        ReadCIDWidths(fontDictionary.GetCOSArray(WKey));
        ReadDW2(fontDictionary);
        ReadVerticalDisplacements(fontDictionary);

        PDFontDescriptor? fontDescriptor = null;
        COSObject? fdIndirectObject = fontDictionary.GetCOSObject(FontDescriptorKey);
        if (fdIndirectObject is not null && resourceCache is not null)
        {
            fontDescriptor = resourceCache.GetFontDescriptor(fdIndirectObject);
        }
        if (fontDescriptor is null)
        {
            COSDictionary? fdDictionary = fontDictionary.GetCOSDictionary(FontDescriptorKey);
            if (fdDictionary is not null)
            {
                fontDescriptor = new PDFontDescriptor(fdDictionary);
                if (resourceCache is not null && fdIndirectObject is not null)
                {
                    resourceCache.Put(fdIndirectObject, fontDescriptor);
                }
            }
        }
        _fontDescriptor = fontDescriptor;
    }

    /// <summary>Returns a hinted normalized outline, or null for descendants without embedded TrueType outlines.</summary>
    public virtual GeneralPath? GetHintedNormalizedPath(int code, int ppem, PDType0Font parent) => null;

    public override PDFontDescriptor? GetFontDescriptor() => _fontDescriptor;

    public virtual int CodeToCID(int code) => code;

    public virtual PDCIDSystemInfo? GetCIDSystemInfo()
    {
        return FontDictionary.GetDictionaryObject(CidSystemInfoKey) is COSDictionary dict
            ? new PDCIDSystemInfo(dict)
            : null;
    }

    /// <summary>Returns true when the CID widths dictionary (W array) contains an explicit entry for the given CID.</summary>
    protected bool HasExplicitCidWidth(int cid) => GetExplicitWidth(cid).HasValue;

    public override bool HasExplicitWidth(int code)
    {
        return HasExplicitCidWidth(CodeToCID(code));
    }

    public override float GetWidth(int code)
    {
        if (GetExplicitWidth(code) is float width)
        {
            return width;
        }

        if (FontDictionary.GetCOSArray(WidthsKey) != null)
        {
            float baseWidth = base.GetWidth(code);
            if (baseWidth > 0)
            {
                return baseWidth;
            }
        }

        return DefaultWidth;
    }

    public override Vector GetPositionVector(int code)
    {
        int cid = CodeToCID(code);
        if (_positionVectors.TryGetValue(cid, out Vector? vector))
        {
            return vector;
        }

        foreach (VerticalDisplacementRange range in _displacementRanges)
        {
            if (range.RangeMatches(cid))
            {
                return range.PositionVector;
            }
        }

        return GetDefaultPositionVector(cid);
    }

    public virtual float GetVerticalDisplacementVectorY(int code)
    {
        int cid = CodeToCID(code);
        if (_verticalDisplacementY.TryGetValue(cid, out float displacement))
        {
            return displacement;
        }

        foreach (VerticalDisplacementRange range in _displacementRanges)
        {
            if (range.RangeMatches(cid))
            {
                return range.VerticalDisplacement;
            }
        }

        return _dw2[1];
    }

    private Vector GetDefaultPositionVector(int cid)
    {
        return new Vector(GetWidthForCid(cid) / 2f, _dw2[0]);
    }

    private float GetWidthForCid(int cid) => GetExplicitWidth(cid) ?? DefaultWidth;

    private float? GetExplicitWidth(int cid)
    {
        if (_widthsByCid.TryGetValue(cid, out float width))
        {
            return width;
        }

        foreach (WidthRange range in _widthRanges)
        {
            if (range.RangeMatches(cid))
            {
                return range.Width;
            }
        }

        return null;
    }

    public override float GetAverageFontWidth()
    {
        if (_averageWidth == 0)
        {
            float totalWidths = 0;
            long characterCount = 0;
            foreach (float width in _widthsByCid.Values)
            {
                if (width > 0)
                {
                    totalWidths += width;
                    characterCount++;
                }
            }

            foreach (WidthRange range in _widthRanges)
            {
                if (range.Width > 0)
                {
                    long rangeSize = (long)range.End - range.Start + 1;
                    totalWidths += rangeSize * range.Width;
                    characterCount += rangeSize;
                }
            }

            if (characterCount != 0)
            {
                _averageWidth = totalWidths / characterCount;
            }

            if (_averageWidth <= 0 || float.IsNaN(_averageWidth))
            {
                _averageWidth = DefaultWidth;
            }
        }

        return _averageWidth;
    }

    private void ReadDW2(COSDictionary fontDictionary)
    {
        // Default position vector and vertical displacement vector.
        COSArray? defaultMetrics = fontDictionary.GetCOSArray(DW2Key);
        if (defaultMetrics != null && defaultMetrics.Size() >= 2 &&
            defaultMetrics.GetObject(0) is COSNumber defaultPositionY &&
            defaultMetrics.GetObject(1) is COSNumber defaultDisplacementY)
        {
            _dw2[0] = defaultPositionY.FloatValue();
            _dw2[1] = defaultDisplacementY.FloatValue();
        }
    }

    private void ReadVerticalDisplacements(COSDictionary fontDictionary)
    {
        // Vertical metrics for individual CIDs.
        COSArray? metrics = fontDictionary.GetCOSArray(W2Key);
        if (metrics == null)
        {
            return;
        }

        int index = 0;
        while (index < metrics.Size())
        {
            if (metrics.GetObject(index) is not COSNumber firstCode)
            {
                index++;
                continue;
            }

            int first = firstCode.IntValue();
            index++;
            if (index >= metrics.Size())
            {
                break;
            }

            COSBase? next = metrics.GetObject(index);
            if (next is COSArray array)
            {
                index++;
                for (int j = 0; j + 2 < array.Size(); j += 3)
                {
                    COSBase? w1y = array.GetObject(j);
                    COSBase? v1x = array.GetObject(j + 1);
                    COSBase? v1y = array.GetObject(j + 2);
                    if (w1y is not COSNumber displacement || v1x is not COSNumber x || v1y is not COSNumber y)
                    {
                        LOG.LogWarning("Expected three numbers, got {W1y}, {V1x}, and {V1y}", w1y, v1x, v1y);
                        break;
                    }

                    int cid = first + j / 3;
                    _verticalDisplacementY[cid] = displacement.FloatValue();
                    _positionVectors[cid] = new Vector(x.FloatValue(), y.FloatValue());
                }

                continue;
            }

            if (next is COSNumber lastCode)
            {
                if (index + 3 >= metrics.Size())
                {
                    LOG.LogWarning("Aborting read of 3 elements of /W2 table at index {Index} with size {Size}",
                        index, metrics.Size());
                    break;
                }

                COSBase? w1y = metrics.GetObject(index + 1);
                COSBase? v1x = metrics.GetObject(index + 2);
                COSBase? v1y = metrics.GetObject(index + 3);
                if (w1y is not COSNumber displacement || v1x is not COSNumber x || v1y is not COSNumber y)
                {
                    LOG.LogWarning("Expected three numbers, got {W1y}, {V1x}, and {V1y}", w1y, v1x, v1y);
                    break;
                }

                _displacementRanges.Add(new VerticalDisplacementRange(
                    first, lastCode.IntValue(), new Vector(x.FloatValue(), y.FloatValue()), displacement.FloatValue()));
                index += 4;
                continue;
            }

            index++;
        }
    }

    private void ReadCIDWidths(COSArray? widths)
    {
        if (widths == null)
        {
            return;
        }

        int index = 0;
        while (index < widths.Size())
        {
            if (widths.GetObject(index) is not COSNumber startNumber)
            {
                LOG.LogWarning("Expected a number array member, got {Value}", widths.GetObject(index));
                index++;
                continue;
            }

            int startCid = startNumber.IntValue();
            index++;
            if (index >= widths.Size())
            {
                LOG.LogWarning("premature end of widths array");
                break;
            }

            if (widths.GetObject(index) is COSArray rangeWidths)
            {
                for (int offset = 0; offset < rangeWidths.Size(); offset++)
                {
                    if (rangeWidths.GetObject(offset) is COSNumber widthNumber)
                    {
                        _widthsByCid[startCid + offset] = widthNumber.FloatValue();
                    }
                    else
                    {
                        LOG.LogWarning("Expected a number array member, got {Value}",
                            rangeWidths.GetObject(offset));
                    }
                }

                index++;
                continue;
            }

            if (widths.GetObject(index) is COSNumber endNumber &&
                index + 1 < widths.Size() &&
                widths.GetObject(index + 1) is COSNumber widthNumberForRange)
            {
                int endCid = endNumber.IntValue();
                float width = widthNumberForRange.FloatValue();
                if (endCid >= startCid)
                {
                    _widthRanges.Add(new WidthRange(startCid, endCid, width));
                }

                index += 2;
                continue;
            }

            COSBase? secondCode = widths.GetObject(index);
            COSBase? rangeWidth = index + 1 < widths.Size() ? widths.GetObject(index + 1) : null;
            LOG.LogWarning("Expected two numbers, got {SecondCode} and {RangeWidth}",
                secondCode, rangeWidth);
            index++;
        }
    }

    private readonly record struct WidthRange(int Start, int End, float Width)
    {
        public bool RangeMatches(int cid) => cid >= Start && cid <= End;
    }

    private sealed class VerticalDisplacementRange
    {
        public VerticalDisplacementRange(int start, int end, Vector positionVector, float verticalDisplacement)
        {
            RangeStart = start;
            RangeEnd = end;
            PositionVector = positionVector;
            VerticalDisplacement = verticalDisplacement;
        }

        private int RangeStart { get; }
        private int RangeEnd { get; }
        public Vector PositionVector { get; }
        public float VerticalDisplacement { get; }

        public bool RangeMatches(int value)
        {
            return value >= RangeStart && value <= RangeEnd;
        }
    }
}
