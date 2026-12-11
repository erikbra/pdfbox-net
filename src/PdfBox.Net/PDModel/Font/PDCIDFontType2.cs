/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/font/PDCIDFontType2.java
 * PDFBOX_SOURCE_COMMIT: 10950c29006e36cfba48e74d4031784e31562cbf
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

using PdfBox.Net.COS;
using PdfBox.Net.FontBox.CFF;
using PdfBox.Net.FontBox.TTF;
using PdfBox.Net.PDModel.Font.Encoding;
using PdfBox.Net.Util.Geometry;

namespace PdfBox.Net.PDModel.Font;

public partial class PDCIDFontType2 : PDCIDFont
{
    private static ILogger<PDCIDFontType2> LOG => PdfBoxLogging.CreateLogger<PDCIDFontType2>();

    private static readonly COSName FontDescriptorKey = COSName.GetPDFName("FontDescriptor");
    private static readonly COSName FontFileKey = COSName.GetPDFName("FontFile");
    private static readonly COSName FontFile2Key = COSName.GetPDFName("FontFile2");
    private static readonly COSName FontFile3Key = COSName.GetPDFName("FontFile3");
    private static readonly COSName CIDToGIDMapKey = COSName.GetPDFName("CIDToGIDMap");

    private readonly TrueTypeFont _trueTypeFont;
    private readonly CmapLookup? _unicodeCmap;
    private readonly int[]? _cidToGid;
    private readonly bool _isEmbedded;
    // PDFBOX-6293: substitute is CID-keyed with a different ROS: this font's CIDs are meaningless
    // in it; resolve glyphs via Unicode instead (only when ordering is Identity).
    private readonly bool _isForeignCIDSubstitute;
    private readonly bool _hasEqualName;
    private int _warnedForNonEmbeddedGid;

    public PDCIDFontType2(COSDictionary dictionary, TrueTypeFont? trueTypeFont = null)
        : this(dictionary, trueTypeFont, null)
    {
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="dictionary">The font dictionary according to the PDF specification.</param>
    /// <param name="trueTypeFont">The true type font used to create the parent font.</param>
    /// <param name="resourceCache">Resource cache; may be <see langword="null"/>.</param>
    public PDCIDFontType2(
        COSDictionary dictionary,
        TrueTypeFont? trueTypeFont,
        ResourceCache? resourceCache)
        : this(dictionary, trueTypeFont, resourceCache, trueTypeFont is not null)
    {
    }

    internal PDCIDFontType2(COSDictionary dictionary, TrueTypeFont? trueTypeFont, ResourceCache? resourceCache, bool isEmbedded)
        : base(dictionary, resourceCache)
    {
        _isEmbedded = isEmbedded;
        _trueTypeFont = trueTypeFont ?? new TrueTypeFont();
        _unicodeCmap = _trueTypeFont.GetUnicodeCmapLookup(false);
        _cidToGid = ReadCidToGidMap(dictionary);
        _isForeignCIDSubstitute = !_isEmbedded && IsForeignCIDFont(_trueTypeFont as OpenTypeFont);
        _hasEqualName = HasEqualName(GetName(), _trueTypeFont.GetName());
    }

    private bool HasEqualName(string name, string trueTypeName)
    {
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(trueTypeName))
        {
            return false;
        }

        if (name == trueTypeName)
        {
            return true;
        }

        name = name.Replace(",", "").Replace("-", "");
        trueTypeName = trueTypeName.Replace(",", "").Replace("-", "");
        // Arial/ArialMT, Tahoma,Italic/Tahoma, etc.
        bool equal = name.Length > 0 && trueTypeName.Length > 0 &&
            (trueTypeName.StartsWith(name, StringComparison.Ordinal) ||
             name.StartsWith(trueTypeName, StringComparison.Ordinal));
        if (!_isEmbedded && !equal)
        {
            LOG.LogDebug("Name {FontName} and TTF name {TrueTypeName} do not match", name, trueTypeName);
        }

        return equal;
    }

    private bool IsForeignCIDFont(OpenTypeFont? substitute)
    {
        if (substitute is null || !substitute.IsPostScript ||
            substitute.GetCFF().GetFont() is not CFFCIDFont cff)
        {
            return false;
        }
        PDCIDSystemInfo? ros = GetCIDSystemInfo();
        return cff.Ordering == "Identity" && (ros is null ||
            ros.Registry != cff.Registry || ros.Ordering != cff.Ordering);
    }

    internal static PDCIDFontType2 Load(COSDictionary dictionary)
    {
        return Load(dictionary, null);
    }

    internal static PDCIDFontType2 Load(COSDictionary dictionary, ResourceCache? resourceCache)
    {
        TrueTypeFont? ttf = null;
        try
        {
            if (dictionary.GetDictionaryObject(FontDescriptorKey) is COSDictionary descriptor)
            {
                ttf = TryParseEmbeddedFont(descriptor, FontFile2Key, preferOpenType: false)
                    ?? TryParseEmbeddedFont(descriptor, FontFile3Key, preferOpenType: true)
                    ?? TryParseEmbeddedFont(descriptor, FontFileKey, preferOpenType: false);
            }
        }
        catch
        {
            // Keep non-throwing CID font construction behavior.
        }

        if (ttf is not null) return new PDCIDFontType2(dictionary, ttf, resourceCache);
        PDCIDFontType2 placeholder = new(dictionary, null, resourceCache);
        CIDFontMapping? mapping = FontMappers.Instance.GetCIDFont(placeholder.GetName(), placeholder.GetFontDescriptor(), placeholder.GetCIDSystemInfo());
        TrueTypeFont? substitute = mapping?.GetFont() as TrueTypeFont;
        return substitute is null ? placeholder : new PDCIDFontType2(dictionary, substitute, resourceCache, isEmbedded: false);
    }

    private static TrueTypeFont? TryParseEmbeddedFont(COSDictionary descriptor, COSName key, bool preferOpenType)
    {
        if (descriptor.GetDictionaryObject(key) is not COSStream fontFile)
        {
            return null;
        }

        byte[] bytes;
        using (Stream stream = fontFile.CreateInputStream())
        using (MemoryStream buffer = new())
        {
            stream.CopyTo(buffer);
            bytes = buffer.ToArray();
        }

        if (bytes.Length == 0)
        {
            return null;
        }

        TrueTypeFont? parsed;
        Exception? parseException;
        if (preferOpenType)
        {
            parsed = TryParseOpenType(bytes, out parseException);
            if (parsed == null)
            {
                parsed = TryParseTrueType(bytes, out Exception? fallbackException);
                parseException ??= fallbackException;
            }
        }
        else
        {
            parsed = TryParseTrueType(bytes, out parseException);
            if (parsed == null)
            {
                parsed = TryParseOpenType(bytes, out Exception? fallbackException);
                parseException ??= fallbackException;
            }
        }
        if (parsed is OpenTypeFont openType && !openType.IsSupportedOTF())
        {
            LOG.LogWarning("Found an OpenType font using CFF2 outlines which are not supported {FontName}",
                descriptor.GetNameAsString(COSName.GetPDFName("FontName")));
            return null;
        }
        if (parsed is null)
        {
            string? fontName = descriptor.GetNameAsString(COSName.GetPDFName("FontName"));
            LOG.LogWarning(parseException, "Could not read embedded OTF for font {FontName}",
                fontName);
        }
        return parsed;
    }

    private static TrueTypeFont? TryParseTrueType(byte[] bytes, out Exception? exception)
    {
        try
        {
            TrueTypeFont font = new TTFParser(isEmbedded: true)
                .ParseEmbedded(new MemoryStream(bytes, writable: false));
            exception = null;
            return font;
        }
        catch (Exception ex)
        {
            exception = ex;
            return null;
        }
    }

    private static TrueTypeFont? TryParseOpenType(byte[] bytes, out Exception? exception)
    {
        try
        {
            TrueTypeFont font = new OTFParser(isEmbedded: true)
                .ParseEmbedded(new MemoryStream(bytes, writable: false));
            exception = null;
            return font;
        }
        catch (Exception ex)
        {
            exception = ex;
            return null;
        }
    }

    public override bool IsVertical()
    {
        return _trueTypeFont.GetVerticalHeader() != null && _trueTypeFont.GetVerticalMetrics() != null;
    }

    public TrueTypeFont GetTrueTypeFont() => _trueTypeFont;
    public override bool IsEmbedded() => _isEmbedded;
    public override bool IsDamaged() => false;

    /// <summary>
    /// Maps a character code to a glyph ID (GID) in the embedded or substitute font.
    /// </summary>
    internal int CodeToGID(int code, PDType0Font parent)
    {
        int cid = parent.CodeToCID(code);
        if (_isEmbedded)
        {
            return CodeToGID(cid);
        }

        if (_cidToGid == null && parent.GetCMap()?.Ordering == "Identity" && _hasEqualName)
        {
            // Treat CID as GID when the matching font is available as a substitute.
            if (Interlocked.Exchange(ref _warnedForNonEmbeddedGid, 1) == 0)
            {
                LOG.LogWarning("Using non-embedded CID2GID identity for font {FontName} / {TrueTypeName}",
                    GetName(), _trueTypeFont.GetName());
            }

            return code >= 0 && code < _trueTypeFont.GetNumberOfGlyphs() ? code : 0;
        }

        if (_cidToGid != null && !IsDamaged() && _hasEqualName)
        {
            return CodeToGID(cid);
        }

        string? unicode = parent.ToUnicode(code);
        if (!string.IsNullOrEmpty(unicode) && _unicodeCmap is not null)
        {
            if (_trueTypeFont is OpenTypeFont otf && otf.IsPostScript && !_isForeignCIDSubstitute) return cid;
            return _unicodeCmap.GetGlyphId(char.ConvertToUtf32(unicode, 0));
        }
        return 0;
    }

    public int CodeToGID(int cid)
    {
        if (_cidToGid != null)
        {
            if (!_isEmbedded && Interlocked.Exchange(ref _warnedForNonEmbeddedGid, 1) == 0)
            {
                LOG.LogWarning("Using non-embedded GIDs in font {FontName}", GetName());
            }
            return (cid >= 0 && cid < _cidToGid.Length) ? _cidToGid[cid] : 0;
        }

        return cid;
    }

    /// <summary>
    /// Returns the ToUnicode string for the given character code via the TTF unicode cmap
    /// when no explicit ToUnicode CMap is present in the font dictionary.
    /// </summary>
    protected override string? ToUnicodeFallback(int code, GlyphList glyphList)
    {
        if (_unicodeCmap != null)
        {
            List<int>? charCodes = _unicodeCmap.GetCharCodes(CodeToGID(code));
            if (charCodes != null && charCodes.Count > 0)
            {
                return char.ConvertFromUtf32(charCodes[0]);
            }
        }

        return base.ToUnicodeFallback(code, glyphList);
    }

    /// <summary>
    /// Returns the width for the given character code. Explicit W/DW dictionary entries take
    /// precedence; when absent, falls back to the TTF advance width scaled to PDF text units.
    /// </summary>
    public override float GetWidth(int code)
    {
        if (HasExplicitCidWidth(code) || FontDictionary.ContainsKey(COSName.GetPDFName("DW")))
        {
            return base.GetWidth(code);
        }

        // Fall back to TTF advance width scaled to 1000-unit PDF space.
        int gid = CodeToGID(code);
        int unitsPerEm = _trueTypeFont.GetUnitsPerEm();
        return _trueTypeFont.GetAdvanceWidth(gid) * 1000f / unitsPerEm;
    }

    public override float GetWidthFromFont(int code)
    {
        int gid = CodeToGID(code);
        int unitsPerEm = _trueTypeFont.GetUnitsPerEm();
        return _trueTypeFont.GetAdvanceWidth(gid) * 1000f / Math.Max(1, unitsPerEm);
    }

    public override float GetHeight(int code)
    {
        return GetBoundingBox().GetHeight();
    }

    public bool HasGlyph(int code) => CodeToGID(code) != 0;

    public GeneralPath GetNormalizedPath(int code)
    {
        int gid = CodeToGID(code);
        return TrueTypePathNormalizer.GetNormalizedPath(_trueTypeFont, gid, drawGidZero: IsEmbedded());
    }

    /// <summary>
    /// Returns a grid-fitted outline for a descendant font's CID, or null when hinting does not apply.
    /// Use the parent font's overload when starting with a character code from a content stream.
    /// </summary>
    /// <param name="code">The character identifier in this descendant font.</param>
    /// <param name="ppem">The pixels per em at which the glyph is rendered.</param>
    public GeneralPath? GetHintedNormalizedPath(int code, int ppem) => IsEmbedded()
        ? TrueTypePathNormalizer.GetHintedNormalizedPath(_trueTypeFont, CodeToGID(code), ppem)
        : null;

    public override GeneralPath? GetHintedNormalizedPath(int code, int ppem, PDType0Font parent) => IsEmbedded()
        ? GetHintedNormalizedPath(parent.CodeToCID(code), ppem)
        : null;

    public GeneralPath GetPath(int code) => GetNormalizedPath(code);

    public byte[] EncodeGlyphId(int glyphId)
    {
        return [(byte)(glyphId >> 8), (byte)glyphId];
    }

    private static int[]? ReadCidToGidMap(COSDictionary dictionary)
    {
        COSBase? entry = dictionary.GetDictionaryObject(CIDToGIDMapKey);
        if (entry is COSName name && string.Equals(name.GetName(), "Identity", StringComparison.Ordinal))
        {
            // Identity: CID == GID, no explicit mapping needed.
            return null;
        }

        if (entry is COSStream stream)
        {
            try
            {
                using Stream input = stream.CreateInputStream();
                using MemoryStream buffer = new();
                input.CopyTo(buffer);
                byte[] bytes = buffer.ToArray();
                int count = bytes.Length / 2;
                int[] map = new int[count];
                for (int i = 0; i < count; i++)
                {
                    map[i] = (bytes[i * 2] << 8) | bytes[i * 2 + 1];
                }

                return map;
            }
            catch
            {
                // Fall back to identity mapping.
            }
        }

        return null;
    }
}
