/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/graphics/image/PDInlineImage.java
 * PDFBOX_SOURCE_COMMIT: 7e9effef313cb0ff091e741d7d4aa58c3b1ecdbf
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: d81ba8749bf5a174828af13b93655a3ccde323ee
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
using PdfBox.Net.Filter;
using PdfBox.Net.PDModel.Resources;
using PdfBox.Net.PDModel.Graphics.Color;

namespace PdfBox.Net.PDModel.Graphics.Image;

public sealed partial class PDInlineImage : PDImage
{
    private static ILogger<PDInlineImage> LOG => PdfBoxLogging.CreateLogger<PDInlineImage>();

    private readonly COSDictionary _parameters;
    private readonly PDResources? _resources;
    private readonly byte[] _rawData;
    private readonly byte[] _decodedData;

    public PDInlineImage(COSDictionary parameters, byte[] data, PDResources? resources)
    {
        _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
        _resources = resources;
        _rawData = data ?? throw new ArgumentNullException(nameof(data));

        IReadOnlyList<COSName> filters = GetFilterNames();
        _decodedData = filters.Count == 0 ? data : DecodeFilters(filters, filters.Count, repairParameters: true) ?? [];
    }

    // Bound each intermediate decoding stage relative to the image and encoded data.
    private byte[]? DecodeFilters(IReadOnlyList<COSName> filters, int count, bool repairParameters)
    {
        long expected = GetExpectedLength();
        long maxLength = Math.Max(expected, _rawData.Length);
        maxLength = Math.Min(maxLength, Array.MaxLength / 4L) * 4;
        int initialLength = (int)Math.Min(expected > 0 ? Math.Min(expected, (long)_rawData.Length * 16) : _rawData.Length,
            Array.MaxLength);
        byte[] currentBytes = _rawData;
        DecodeResult? decodeResult = null;
        using LimitedOutputStream output = new(initialLength, maxLength);
        for (int i = 0; i < count; i++)
        {
            output.SetLength(0);
            output.Position = 0;
            using MemoryStream input = new(currentBytes, writable: false);
            Filter.Filter filter = FilterFactory.Instance.GetFilter(filters[i]);
            try
            {
                decodeResult = filter.Decode(input, output, _parameters, i, DecodeOptions.DEFAULT);
            }
            catch (IOException) when (output.IsLimitExceeded)
            {
                // Some filters propagate the limit exception while others catch it.
            }
            if (output.IsLimitExceeded)
            {
                LOG.LogWarning("Inline image skipped, its data decoded with {Filter} is longer than {MaxLength} bytes",
                    filters[i].GetName(), maxLength);
                return null;
            }
            currentBytes = output.ToArray();
        }
        if (repairParameters && decodeResult is not null)
        {
            _parameters.AddAll(decodeResult.GetParameters());
        }
        return currentBytes;
    }

    private long GetExpectedLength()
    {
        int width = GetWidth();
        int height = GetHeight();
        int bits = GetBitsPerComponent();
        if (width <= 0 || height <= 0 || bits <= 0)
        {
            return 0;
        }
        int components;
        try
        {
            components = GetColorSpace().GetNumberOfComponents();
        }
        catch (IOException ex)
        {
            LOG.LogDebug(ex, "Could not determine inline image color space, assuming four components");
            components = 4;
        }
        if (components <= 0)
        {
            return 0;
        }
        try
        {
            long rowLength = checked(((long)width * components * bits + 7) / 8);
            return checked(rowLength * height);
        }
        catch (OverflowException)
        {
            return long.MaxValue;
        }
    }

    public override COSDictionary GetCOSObject() => _parameters;

    public override int GetBitsPerComponent() => IsStencil()
        ? 1
        : GetInt(COSName.GetPDFName("BPC"), COSName.BITS_PER_COMPONENT, -1);

    public override void SetBitsPerComponent(int bitsPerComponent)
    {
        _parameters.SetInt(COSName.GetPDFName("BPC"), bitsPerComponent);
    }

    public override PDColorSpace GetColorSpace()
    {
        COSBase? colorSpace = _parameters.GetDictionaryObject(COSName.CS, COSName.COLORSPACE);
        if (colorSpace is not null)
        {
            return CreateColorSpace(colorSpace);
        }

        if (IsStencil())
        {
            return PDDeviceGray.Instance;
        }

        throw new IOException("Could not determine inline image color space.");
    }

    public override void SetColorSpace(PDColorSpace? colorSpace)
    {
        _parameters.SetItem(COSName.CS, colorSpace?.GetCOSObject());
    }

    public override int GetHeight() => GetInt(COSName.H, COSName.HEIGHT, -1);

    public override void SetHeight(int height)
    {
        _parameters.SetInt(COSName.H, height);
    }

    public override int GetWidth() => GetInt(COSName.GetPDFName("W"), COSName.WIDTH, -1);

    public override void SetWidth(int width)
    {
        _parameters.SetInt(COSName.GetPDFName("W"), width);
    }

    public override bool GetInterpolate() => GetBoolean(COSName.GetPDFName("I"), COSName.GetPDFName("Interpolate"), false);

    public override void SetInterpolate(bool value)
    {
        _parameters.SetBoolean(COSName.GetPDFName("I"), value);
    }

    public IList<string> GetFilters() => GetFilterNames().Select(static name => name.GetName()).ToList();

    public void SetFilters(IList<string> filters)
    {
        ArgumentNullException.ThrowIfNull(filters);

        if (filters.Count == 0)
        {
            _parameters.RemoveItem(COSName.F);
            _parameters.RemoveItem(COSName.FILTER);
            return;
        }

        if (filters.Count == 1)
        {
            _parameters.SetItem(COSName.F, COSName.GetPDFName(filters[0]));
            return;
        }

        COSArray array = new();
        foreach (string filter in filters)
        {
            array.Add(COSName.GetPDFName(filter));
        }

        _parameters.SetItem(COSName.F, array);
    }

    public override void SetDecode(COSArray? decode)
    {
        _parameters.SetItem(COSName.GetPDFName("D"), decode);
    }

    public override COSArray? GetDecode()
    {
        return _parameters.GetDictionaryObject(COSName.GetPDFName("D"), COSName.DECODE) as COSArray;
    }

    public override bool IsStencil() => GetBoolean(COSName.GetPDFName("IM"), COSName.IMAGE_MASK, false);

    public override void SetStencil(bool isStencil)
    {
        _parameters.SetBoolean(COSName.GetPDFName("IM"), isStencil);
    }

    public override Stream CreateInputStream() => new MemoryStream(_decodedData, writable: false);

    public override Stream CreateInputStream(DecodeOptions options) => CreateInputStream();

    public override Stream CreateInputStream(IList<string> stopFilters)
    {
        stopFilters ??= Array.Empty<string>();
        IReadOnlyList<COSName> filters = GetFilterNames();
        int count = 0;
        while (count < filters.Count && !stopFilters.Contains(filters[count].GetName(), StringComparer.Ordinal))
        {
            count++;
        }
        byte[] decoded = count == 0 ? _rawData : DecodeFilters(filters, count, repairParameters: false) ?? [];
        return new MemoryStream(decoded, writable: false);
    }

    public override bool IsEmpty() => _decodedData.Length == 0;

    public override byte[] GetData() => (byte[])_decodedData.Clone();

    private IReadOnlyList<COSName> GetFilterNames()
    {
        COSBase? filters = _parameters.GetDictionaryObject(COSName.F, COSName.FILTER);
        if (filters is COSName filterName)
        {
            return [filterName];
        }

        if (filters is COSArray array)
        {
            List<COSName> names = new();
            for (int i = 0; i < array.Size(); i++)
            {
                if (array.GetObject(i) is COSName name)
                {
                    names.Add(name);
                }
            }

            return names;
        }

        return [];
    }

    private PDColorSpace CreateColorSpace(COSBase colorSpace)
    {
        if (colorSpace is COSName name)
        {
            return PDColorSpace.Create(ToLongName(name), _resources);
        }

        if (colorSpace is COSArray array && array.Size() > 1 && array.GetObject(0) is COSName type)
        {
            if (type.GetName() is "I" or "Indexed")
            {
                COSArray converted = new();
                converted.AddAll(array);
                converted.Set(0, COSName.GetPDFName("Indexed"));
                converted.Set(1, ToLongName(array.GetObject(1) ?? throw new IOException("Indexed inline image color space missing base color space.")));
                return PDColorSpace.Create(converted, _resources);
            }

            throw new IOException($"Illegal type of inline image color space: {type.GetName()}");
        }

        throw new IOException($"Illegal type of object for inline image color space: {colorSpace}");
    }

    private static COSBase ToLongName(COSBase colorSpace)
    {
        if (Equals(colorSpace, COSName.GetPDFName("RGB")))
        {
            return COSName.GetPDFName("DeviceRGB");
        }

        if (Equals(colorSpace, COSName.GetPDFName("CMYK")))
        {
            return COSName.GetPDFName("DeviceCMYK");
        }

        if (Equals(colorSpace, COSName.GetPDFName("G")))
        {
            return COSName.GetPDFName("DeviceGray");
        }

        return colorSpace;
    }

    private int GetInt(COSName firstKey, COSName secondKey, int defaultValue)
    {
        return _parameters.GetDictionaryObject(firstKey, secondKey) is COSNumber number ? number.IntValue() : defaultValue;
    }

    private bool GetBoolean(COSName firstKey, COSName secondKey, bool defaultValue)
    {
        return _parameters.GetDictionaryObject(firstKey, secondKey) is COSBoolean booleanValue ? booleanValue.GetValue() : defaultValue;
    }

    private sealed class ByteArrayInputStream : MemoryStream
    {
        public ByteArrayInputStream(byte[] buffer)
            : base(buffer, writable: false)
        {
        }
    }
    private sealed class LimitedOutputStream(int capacity, long maxLength) : MemoryStream(capacity)
    {
        public bool IsLimitExceeded { get; private set; }

        public override void Write(byte[] buffer, int offset, int count)
        {
            CheckLength(count);
            base.Write(buffer, offset, count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            CheckLength(buffer.Length);
            base.Write(buffer);
        }

        public override void WriteByte(byte value)
        {
            CheckLength(1);
            base.WriteByte(value);
        }

        private void CheckLength(int count)
        {
            if (count > maxLength - Position)
            {
                IsLimitExceeded = true;
                throw new IOException($"Decoded data is longer than {maxLength} bytes");
            }
        }
    }
}
