/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/font/PDType0Font.java
 * PDFBOX_SOURCE_COMMIT: bf37c60dfa43cb9fb21497b44a667d091d809084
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

using PdfBox.Net.COS;
using PdfBox.Net.FontBox.CMap;
using PdfBox.Net.FontBox.TTF;
using PdfBox.Net.FontBox.Util;
using PdfBox.Net.IO;
using PdfBox.Net.PDModel.Font.Encoding;
using PdfBox.Net.Util;
using PdfBox.Net.Util.Geometry;

namespace PdfBox.Net.PDModel.Font;

public partial class PDType0Font : PDVectorFont
{
    private static ILogger<PDType0Font> LOG => PdfBoxLogging.CreateLogger<PDType0Font>();

    private static readonly COSName EncodingKey = COSName.GetPDFName("Encoding");
    private static readonly COSName CidSystemInfoKey = COSName.GetPDFName("CIDSystemInfo");
    private static readonly COSName BaseFontKey = COSName.GetPDFName("BaseFont");
    private static readonly COSName DescendantFontsKey = COSName.GetPDFName("DescendantFonts");
    private static readonly COSName FontDescriptorKey = COSName.GetPDFName("FontDescriptor");
    private static readonly COSName FontFile2Key = COSName.GetPDFName("FontFile2");
    private static readonly COSName ToUnicodeKey = COSName.GetPDFName("ToUnicode");

    private readonly PDCIDFont? _descendantFont;
    private readonly CMap? _cMap;
    private readonly CMap? _cMapUcs2;
    private readonly bool _isCMapPredefined;
    private readonly bool _isDescendantCjk;
    private readonly HashSet<int> _noUnicode = [];

    public PDType0Font(COSDictionary dictionary, PDCIDFont? descendantFont)
        : base(dictionary)
    {
        _descendantFont = descendantFont;
        (_cMap, _isCMapPredefined) = ReadEncodingCMap(dictionary);
        _isDescendantCjk = IsDescendantCjk(descendantFont);
        _cMapUcs2 = ReadUcs2CMap(dictionary, _cMap, _isCMapPredefined, _isDescendantCjk);
    }

    internal static PDType0Font Load(COSDictionary dictionary)
    {
        return Load(dictionary, null);
    }

    internal static PDType0Font Load(COSDictionary dictionary, ResourceCache? resourceCache)
    {
        PDCIDFont? descendant = null;
        COSArray? descendants = dictionary.GetCOSArray(COSName.GetPDFName("DescendantFonts"));
        if (descendants != null && descendants.Size() > 0 &&
            descendants.GetObject(0) is COSDictionary descendantDict)
        {
            COSBase? descendantFontBaseObject = descendants.Get(0);
            if (resourceCache is not null && descendantFontBaseObject is COSObject indirect)
            {
                descendant = resourceCache.GetCIDFont(indirect);
            }
            if (descendant is null)
            {
                descendant = PDFontFactory.CreateDescendantFont(descendantDict, resourceCache);
                if (resourceCache is not null &&
                    descendantFontBaseObject is COSObject descendantIndirect)
                {
                    resourceCache.Put(descendantIndirect, descendant);
                }
            }
        }

        return new PDType0Font(dictionary, descendant);
    }

    public static PDType0Font Load(PDDocument document, string filePath)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrEmpty(filePath);
        using FileStream input = File.OpenRead(filePath);
        return Load(document, input);
    }

    public static PDType0Font Load(PDDocument document, Stream input)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(input);
        using MemoryStream buffer = new();
        input.CopyTo(buffer);
        return Load(document, buffer.ToArray());
    }

    /// <summary>
    /// Loads a TTF to be embedded into a document as a composite (Type 0) font.
    /// The <paramref name="embedSubset"/> flag is accepted for API parity with the upstream Java
    /// method but is currently ignored — the full font is always embedded.
    /// </summary>
    /// <param name="document">The PDF document that will hold the embedded font.</param>
    /// <param name="input">A TTF font stream. It will be read to completion before returning.</param>
    /// <param name="embedSubset">
    /// When <see langword="true"/> in upstream Java, only the glyphs actually used in the
    /// document are embedded (subsetting). This parameter is currently ignored in this port.
    /// </param>
    /// <returns>A <see cref="PDType0Font"/> instance.</returns>
    public static PDType0Font Load(PDDocument document, Stream input, bool embedSubset)
        => Load(document, input);

    // Shared by glyph-layout loaders that have already buffered the font for two consumers.
    internal static PDType0Font Load(PDDocument document, byte[] fontBytes)
        => new(document, fontBytes, embedSubset: false, vertical: false);

    /// <summary>Creates a composite font from TrueType font bytes.</summary>
    /// <remarks>The native loader embeds the complete font.</remarks>
    protected PDType0Font(PDDocument document, byte[] fontBytes, bool embedSubset, bool vertical)
        : this(BuildEmbeddedFont(document, new TTFParser().Parse(fontBytes), fontBytes, closeTtf: true, vertical))
    {
    }

    /// <summary>Creates a composite font from a parsed TrueType font.</summary>
    /// <remarks>The native loader embeds the complete font.</remarks>
    protected PDType0Font(PDDocument document, TrueTypeFont trueTypeFont, bool embedSubset, bool closeTtf, bool vertical)
        : this(BuildEmbeddedFont(document, trueTypeFont, ReadOriginalFont(trueTypeFont), closeTtf, vertical))
    {
    }

    private PDType0Font((COSDictionary Dictionary, PDCIDFont Descendant) font)
        : this(font.Dictionary, font.Descendant)
    {
    }

    private static byte[] ReadOriginalFont(TrueTypeFont trueTypeFont)
    {
        ArgumentNullException.ThrowIfNull(trueTypeFont);
        using Stream input = trueTypeFont.GetOriginalData();
        using MemoryStream bytes = new();
        input.CopyTo(bytes);
        return bytes.ToArray();
    }

    private static (COSDictionary Dictionary, PDCIDFont Descendant) BuildEmbeddedFont(
        PDDocument document, TrueTypeFont trueTypeFont, byte[] fontBytes, bool closeTtf, bool vertical)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (closeTtf)
        {
            document.RegisterTrueTypeFontForClosing(trueTypeFont);
        }

        string baseFontName = trueTypeFont.GetName();
        if (string.IsNullOrWhiteSpace(baseFontName))
        {
            baseFontName = "CIDFont+F0";
        }

        COSDictionary descendantDictionary = new();
        descendantDictionary.SetItem(COSName.TYPE, COSName.GetPDFName("Font"));
        descendantDictionary.SetName(COSName.SUBTYPE, "CIDFontType2");
        descendantDictionary.SetName(BaseFontKey, baseFontName);
        descendantDictionary.SetItem(CidSystemInfoKey, CreateIdentitySystemInfo());
        descendantDictionary.SetItem(COSName.GetPDFName("CIDToGIDMap"), COSName.GetPDFName("Identity"));
        descendantDictionary.SetInt(COSName.GetPDFName("DW"), 1000);
        descendantDictionary.SetItem(COSName.GetPDFName("W"), CreateWidths(trueTypeFont));

        COSDictionary descriptor = CreateFontDescriptor(trueTypeFont, baseFontName);
        COSStream fontFile = document.GetDocument().CreateCOSStream();
        fontFile.SetKey(document.AllocateObjectKey());
        using (Stream output = fontFile.CreateOutputStream(COSName.FLATE_DECODE))
        {
            output.Write(fontBytes, 0, fontBytes.Length);
        }
        fontFile.SetInt(COSName.GetPDFName("Length1"), fontBytes.Length);
        descriptor.SetItem(FontFile2Key, fontFile);
        descendantDictionary.SetItem(FontDescriptorKey, descriptor);

        COSDictionary type0Dictionary = new();
        type0Dictionary.SetItem(COSName.TYPE, COSName.GetPDFName("Font"));
        type0Dictionary.SetName(COSName.SUBTYPE, "Type0");
        type0Dictionary.SetName(BaseFontKey, baseFontName);
        type0Dictionary.SetItem(EncodingKey, COSName.GetPDFName(vertical ? "Identity-V" : "Identity-H"));

        COSArray descendants = new();
        descendants.Add(descendantDictionary);
        type0Dictionary.SetItem(DescendantFontsKey, descendants);

        COSStream toUnicode = document.GetDocument().CreateCOSStream();
        toUnicode.SetKey(document.AllocateObjectKey());
        using (Stream output = toUnicode.CreateOutputStream(COSName.FLATE_DECODE))
        {
            CreateToUnicode(trueTypeFont).WriteTo(output);
        }
        type0Dictionary.SetItem(ToUnicodeKey, toUnicode);

        PDCIDFontType2 descendantFont = new(descendantDictionary, trueTypeFont);
        return (type0Dictionary, descendantFont);
    }

    private static COSDictionary CreateIdentitySystemInfo()
    {
        COSDictionary systemInfo = new();
        systemInfo.SetString(COSName.GetPDFName("Registry"), "Adobe");
        systemInfo.SetString(COSName.GetPDFName("Ordering"), "Identity");
        systemInfo.SetInt(COSName.GetPDFName("Supplement"), 0);
        return systemInfo;
    }

    private static COSArray CreateWidths(TrueTypeFont trueTypeFont)
    {
        int unitsPerEm = Math.Max(1, trueTypeFont.GetUnitsPerEm());
        COSArray glyphWidths = new();
        for (int gid = 0; gid < trueTypeFont.GetNumberOfGlyphs(); gid++)
        {
            glyphWidths.Add(COSInteger.Get((long)MathF.Round(trueTypeFont.GetAdvanceWidth(gid) * 1000f / unitsPerEm)));
        }

        COSArray widths = new();
        widths.Add(COSInteger.ZERO);
        widths.Add(glyphWidths);
        return widths;
    }

    private static COSDictionary CreateFontDescriptor(TrueTypeFont trueTypeFont, string baseFontName)
    {
        COSDictionary descriptor = new();
        descriptor.SetItem(COSName.TYPE, COSName.GetPDFName("FontDescriptor"));
        descriptor.SetName(COSName.GetPDFName("FontName"), baseFontName);
        descriptor.SetInt(COSName.GetPDFName("Flags"), 4);
        BoundingBox bbox = trueTypeFont.GetFontBBox();
        descriptor.SetItem(COSName.GetPDFName("FontBBox"), COSArray.Of(
            bbox.GetLowerLeftX(), bbox.GetLowerLeftY(), bbox.GetUpperRightX(), bbox.GetUpperRightY()));
        descriptor.SetFloat(COSName.GetPDFName("ItalicAngle"), trueTypeFont.GetPostScript()?.ItalicAngle ?? 0);
        descriptor.SetFloat(COSName.GetPDFName("Ascent"), bbox.GetUpperRightY());
        descriptor.SetFloat(COSName.GetPDFName("Descent"), bbox.GetLowerLeftY());
        descriptor.SetFloat(COSName.GetPDFName("CapHeight"),
            trueTypeFont.GetOS2Windows()?.GetCapHeight() * 1000f / Math.Max(1, trueTypeFont.GetUnitsPerEm())
            ?? bbox.GetUpperRightY());
        descriptor.SetFloat(COSName.GetPDFName("StemV"), 80);
        return descriptor;
    }

    private static ToUnicodeWriter CreateToUnicode(TrueTypeFont trueTypeFont)
    {
        ToUnicodeWriter writer = new();
        CmapLookup? cmap = trueTypeFont.GetUnicodeCmapLookup(false);
        if (cmap == null)
        {
            return writer;
        }

        for (int gid = 0; gid < trueTypeFont.GetNumberOfGlyphs(); gid++)
        {
            int? codePoint = cmap.GetCharCodes(gid)?.FirstOrDefault(code =>
                code >= 0 && code <= 0x10FFFF && (code < 0xD800 || code > 0xDFFF));
            if (codePoint.HasValue && (codePoint.Value != 0 || cmap.GetGlyphId(0) == gid))
            {
                writer.Add(gid, char.ConvertFromUtf32(codePoint.Value));
            }
        }
        return writer;
    }

    public int CodeToCID(int code)
    {
        if (_cMap != null)
        {
            return _cMap.ToCID(code);
        }

        return _descendantFont?.CodeToCID(code) ?? code;
    }

    public PDCIDFont? GetDescendantFont() => _descendantFont;
    public CMap? GetCMap() => _cMap;
    public CMap? GetCMapUCS2() => _cMapUcs2;
    public string GetBaseFont() => base.GetName();

    public override bool IsVertical() => _cMap?.WMode == 1;
    public override bool IsEmbedded() => _descendantFont?.IsEmbedded() ?? false;
    public override bool IsDamaged() => _descendantFont?.IsDamaged() ?? false;
    public override Matrix GetFontMatrix() => _descendantFont?.GetFontMatrix() ?? base.GetFontMatrix();
    public override string GetName() => GetBaseFont();
    public override bool IsStandard14() => false;
    public override bool HasExplicitWidth(int code) => _descendantFont?.HasExplicitWidth(CodeToCID(code)) ?? base.HasExplicitWidth(code);
    public override float GetWidthFromFont(int code) => _descendantFont is PDCIDFontType0 type0
        ? type0.GetWidthFromFont(code, this)
        : _descendantFont?.GetWidthFromFont(CodeToCID(code)) ?? base.GetWidthFromFont(code);
    public override float GetWidth(int code) => _descendantFont?.GetWidth(CodeToCID(code)) ?? base.GetWidth(code);
    public override float GetAverageFontWidth() => _descendantFont?.GetAverageFontWidth() ?? base.GetAverageFontWidth();
    protected override bool IsEncodedViaSubstitute()
    {
        // PDFBOX-6292: Identity CMap without ToUnicode: Encode returns the substitute's GIDs.
        return !IsEmbedded() && _descendantFont is PDCIDFontType2 &&
            _cMap?.Name?.StartsWith("Identity-", StringComparison.Ordinal) == true &&
            !FontDictionary.ContainsKey(COSName.GetPDFName("ToUnicode"));
    }
    public override PDFontDescriptor? GetFontDescriptor() => base.GetFontDescriptor() ?? _descendantFont?.GetFontDescriptor();

    public override float GetStringWidth(string text)
    {
        float width = 0;
        foreach (System.Text.Rune rune in text.EnumerateRunes())
        {
            if (!CodepointToWidthMap.TryGetValue(rune.Value, out float codepointWidth))
            {
                codepointWidth = 0;
                using MemoryStream input = new(Encode(rune.Value), writable: false);
                while (input.Position < input.Length) codepointWidth += GetWidth(ReadCode(input));
                CodepointToWidthMap[rune.Value] = codepointWidth;
            }
            width += codepointWidth;
        }
        return width;
    }

    protected override byte[] Encode(int unicode)
    {
        if (CodepointToEncodingMap.TryGetValue(unicode, out byte[]? cached)) return cached;
        if (_descendantFont is not PDCIDFontType2 type2)
            return base.Encode(unicode);
        int cid = -1;
        string? cmapName = _cMap?.Name;
        if (type2.IsEmbedded())
        {
            if (cmapName?.StartsWith("Identity-", StringComparison.Ordinal) == true)
            {
                if (type2.GetTrueTypeFont().GetUnicodeCmapLookup(false) is CmapLookup cmap)
                    cid = cmap.GetGlyphId(unicode);
            }
            else if (_cMapUcs2 is not null)
            {
                cid = _cMapUcs2.ToCID(unicode);
            }
            if (cid == -1)
            {
                byte[]? codes = GetToUnicodeCMap()?.GetCodesFromUnicode(char.ConvertFromUtf32(unicode));
                if (codes is not null)
                {
                    CodepointToEncodingMap[unicode] = codes;
                    return codes;
                }
                cid = 0;
            }
        }
        else if (cmapName?.StartsWith("Uni", StringComparison.Ordinal) == true && _cMapUcs2 is not null)
        {
            if (unicode > 0xFFFF)
            {
                if (!cmapName.Contains("UTF16", StringComparison.Ordinal))
                {
                    throw new ArgumentException($"U+{unicode:X4} can't be encoded with {cmapName}");
                }

                byte[] codes = System.Text.Encoding.BigEndianUnicode.GetBytes(char.ConvertFromUtf32(unicode));
                CodepointToEncodingMap[unicode] = codes;
                return codes;
            }
            cid = unicode; // Predefined Uni CMap codes are raw UTF-16BE Unicode values.
        }
        else
            cid = type2.GetTrueTypeFont().GetUnicodeCmapLookup(false)?.GetGlyphId(unicode) ?? 0;
        if (cid == 0) throw new ArgumentException($"No glyph for U+{unicode:X4} in font {GetName()}");
        byte[] encoded = type2.EncodeGlyphId(cid);
        CodepointToEncodingMap[unicode] = encoded;
        return encoded;
    }

    public override int ReadCode(Stream input)
    {
        return _cMap?.ReadCode(input) ?? base.ReadCode(input);
    }

    public override Vector GetDisplacement(int code)
    {
        return IsVertical()
            ? new Vector(0, _descendantFont?.GetVerticalDisplacementVectorY(CodeToCID(code)) / 1000f ?? 0f)
            : new Vector(GetWidth(code) / 1000f, 0);
    }

    public override Vector GetPositionVector(int code)
    {
        return _descendantFont?.GetPositionVector(CodeToCID(code)).Scale(-1 / 1000f) ?? base.GetPositionVector(code);
    }

    public override string? ToUnicode(int code, GlyphList glyphList)
    {
        string? unicode = base.ToUnicode(code, glyphList);
        if (!string.IsNullOrEmpty(unicode))
        {
            return unicode;
        }

        if ((_isCMapPredefined || _isDescendantCjk) && _cMapUcs2 != null)
        {
            int cid = CodeToCID(code);
            string? mapped = _cMapUcs2.ToUnicode(cid);
            if (!string.IsNullOrEmpty(mapped))
            {
                return mapped;
            }
        }

        string? descendantUnicode = _descendantFont?.ToUnicode(CodeToCID(code), glyphList);
        if (descendantUnicode is null && LOG.IsEnabled(LogLevel.Warning) && _noUnicode.Add(code))
        {
            LOG.LogWarning("No Unicode mapping for {CID} ({Code}) in font {FontName}",
                $"CID+{CodeToCID(code)}", code, GetName());
        }

        return descendantUnicode;
    }

    public override string? ToUnicode(int code) => ToUnicode(code, GlyphList.GetAdobeGlyphList());

    public override BoundingBox GetBoundingBox()
    {
        BoundingBox bbox = base.GetBoundingBox();
        return bbox.GetWidth() == 0 && bbox.GetHeight() == 0
            ? _descendantFont?.GetBoundingBox() ?? bbox
            : bbox;
    }

    public override bool HasGlyph(int code)
    {
        if (_descendantFont is PDCIDFontType0 type0)
        {
            return type0.HasGlyph(code, this);
        }
        if (_descendantFont is PDCIDFontType2 type2)
        {
            int gid = type2.CodeToGID(code, this);
            return type2.GetTrueTypeFont() is OpenTypeFont otf && otf.IsPostScript
                ? gid != 0
                : type2.GetTrueTypeFont().GetGlyph()?.GetGlyph(gid) != null;
        }

        return false;
    }

    public int CodeToGID(int code)
    {
        if (_descendantFont is PDCIDFontType0 type0)
        {
            return type0.CodeToGID(code, this);
        }
        return _descendantFont is PDCIDFontType2 type2
            ? type2.CodeToGID(code, this)
            : CodeToCID(code);
    }

    public override GeneralPath GetNormalizedPath(int code)
    {
        if (_descendantFont is PDCIDFontType0 type0)
        {
            return type0.GetPath(code, this);
        }
        if (_descendantFont is PDCIDFontType2 type2)
        {
            int gid = type2.CodeToGID(code, this);
            return TrueTypePathNormalizer.GetNormalizedPath(
                type2.GetTrueTypeFont(),
                gid,
                drawGidZero: type2.IsEmbedded());
        }

        return new GeneralPath();
    }

    public override GeneralPath? GetHintedNormalizedPath(int code, int ppem) =>
        _descendantFont?.GetHintedNormalizedPath(code, ppem, this);

    public override GeneralPath GetPath(int code) => GetNormalizedPath(code);

    public override float GetHeight(int code)
    {
        return _descendantFont?.GetHeight(CodeToCID(code)) ?? base.GetHeight(code);
    }

    public override string ToString()
    {
        string? descendant = _descendantFont?.GetType().Name;
        return $"{GetType().Name}/{descendant}, PostScript name: {GetBaseFont()}";
    }

    private static (CMap? CMap, bool IsPredefined) ReadEncodingCMap(COSDictionary dictionary)
    {
        COSBase? encoding = dictionary.GetDictionaryObject(EncodingKey);
        if (encoding is COSName encodingName)
        {
            CMap? predefined = TryParsePredefinedCMap(encodingName.GetName());
            if (predefined == null &&
                (string.Equals(encodingName.GetName(), "Identity-H", StringComparison.Ordinal) ||
                 string.Equals(encodingName.GetName(), "Identity-V", StringComparison.Ordinal)))
            {
                predefined = CreateIdentityCMap(encodingName.GetName());
            }

            if (predefined is null)
            {
                LOG.LogWarning("Invalid Encoding CMap in font {FontName}",
                    dictionary.GetNameAsString(BaseFontKey));
            }

            return (predefined, predefined != null);
        }

        if (encoding is not null)
        {
            CMap? embedded = ReadCMap(encoding);
            if (embedded is null)
            {
                LOG.LogWarning("Invalid Encoding CMap in font {FontName}",
                    dictionary.GetNameAsString(BaseFontKey));
            }
            return (embedded, false);
        }

        return (null, false);
    }

    private static CMap? ReadUcs2CMap(COSDictionary dictionary, CMap? cMap, bool isCMapPredefined, bool isDescendantCjk)
    {
        string? baseName = null;
        if (isDescendantCjk && dictionary.GetCOSArray(COSName.GetPDFName("DescendantFonts"))?.GetObject(0) is COSDictionary descendantDict)
        {
            if (descendantDict.GetDictionaryObject(CidSystemInfoKey) is COSDictionary cidSystemInfoDict)
            {
                PDCIDSystemInfo cidSystemInfo = new(cidSystemInfoDict);
                baseName = $"{cidSystemInfo.Registry}-{cidSystemInfo.Ordering}-{cidSystemInfo.Supplement}";
            }
        }
        else if (isCMapPredefined && dictionary.GetDictionaryObject(EncodingKey) is COSName encodingName)
        {
            baseName = encodingName.GetName();
        }
        else if (isDescendantCjk && cMap != null && !string.IsNullOrWhiteSpace(cMap.Name))
        {
            baseName = cMap.Name;
        }

        if (string.IsNullOrWhiteSpace(baseName))
        {
            return null;
        }

        CMap? predefined = TryParsePredefinedCMap(baseName);
        if (predefined is null || string.IsNullOrWhiteSpace(predefined.Registry) || string.IsNullOrWhiteSpace(predefined.Ordering))
        {
            return null;
        }

        string ucs2Name = $"{predefined.Registry}-{predefined.Ordering}-UCS2";
        return TryParsePredefinedCMap(ucs2Name);
    }

    private static bool IsDescendantCjk(PDCIDFont? descendantFont)
    {
        PDCIDSystemInfo? ros = descendantFont?.GetCIDSystemInfo();
        if (ros == null || !string.Equals(ros.Registry, "Adobe", StringComparison.Ordinal))
        {
            return false;
        }

        return string.Equals(ros.Ordering, "GB1", StringComparison.Ordinal) ||
               string.Equals(ros.Ordering, "CNS1", StringComparison.Ordinal) ||
               string.Equals(ros.Ordering, "Japan1", StringComparison.Ordinal) ||
               string.Equals(ros.Ordering, "Korea1", StringComparison.Ordinal);
    }

    private static CMap? TryParsePredefinedCMap(string name)
    {
        try
        {
            return new CMapParser().ParsePredefined(name);
        }
        catch
        {
            return null;
        }
    }

    private static CMap CreateIdentityCMap(string name)
    {
        string wMode = string.Equals(name, "Identity-V", StringComparison.Ordinal) ? "/WMode 1 def\n" : string.Empty;
        string identityMap = $$"""
/CIDInit /ProcSet findresource begin
12 dict begin
begincmap
/CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> def
/CMapName /{{name}} def
/CMapType 1 def
{{wMode}}1 begincodespacerange
<0000> <FFFF>
endcodespacerange
1 begincidrange
<0000> <FFFF> 0
endcidrange
endcmap
CMapName currentdict /CMap defineresource pop
end
end
""";

        byte[] bytes = System.Text.Encoding.ASCII.GetBytes(identityMap);
        using RandomAccessRead randomAccess = new RandomAccessReadBuffer(bytes);
        return new CMapParser().Parse(randomAccess);
    }

    private static CMap? ReadCMap(COSBase encoding)
    {
        if (encoding is not COSStream stream)
        {
            return null;
        }

        try
        {
            using Stream input = stream.CreateInputStream();
            using MemoryStream buffer = new();
            input.CopyTo(buffer);
            using RandomAccessRead randomAccess = new RandomAccessReadBuffer(buffer.ToArray());
            return new CMapParser().Parse(randomAccess);
        }
        catch
        {
            return null;
        }
    }
}
