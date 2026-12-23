/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/graphics/color/PDColorSpace.java
 * PDFBOX_SOURCE_COMMIT: 7e9effef313cb0ff091e741d7d4aa58c3b1ecdbf
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: dbb7599895f4e7857873b511e37ed63129411691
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
using PdfBox.Net.PDModel.Resources;

namespace PdfBox.Net.PDModel.Graphics.Color;

public abstract class PDColorSpace : COSObjectable
{
    private static readonly COSName DeviceGray = COSName.GetPDFName("DeviceGray");
    private static readonly COSName DeviceRGB = COSName.GetPDFName("DeviceRGB");
    private static readonly COSName DeviceCMYK = COSName.GetPDFName("DeviceCMYK");
    private static readonly COSName Pattern = COSName.GetPDFName("Pattern");
    private static readonly COSName CalGray = COSName.GetPDFName("CalGray");
    private static readonly COSName CalRGB = COSName.GetPDFName("CalRGB");
    private static readonly COSName Lab = COSName.GetPDFName("Lab");
    private static readonly COSName ICCBased = COSName.GetPDFName("ICCBased");
    private static readonly COSName Indexed = COSName.GetPDFName("Indexed");
    private static readonly COSName Separation = COSName.GetPDFName("Separation");
    private static readonly COSName DeviceN = COSName.GetPDFName("DeviceN");

    protected COSBase _cosObject;

    protected PDColorSpace(COSBase cosObject)
    {
        _cosObject = cosObject;
    }

    /// <summary>Clamps color components to their allowed ranges, normally zero to one.</summary>
    public virtual void Clamp(float[] values)
    {
        for (int i = 0; i < values.Length; i++) values[i] = Math.Clamp(values[i], 0, 1);
    }

    public static PDColorSpace Create(COSBase? colorSpace)
    {
        return Create(colorSpace, null);
    }

    /// <summary>Creates a color space using the current resource resolution rules.</summary>
    /// <param name="colorSpace">Color space name or array.</param>
    /// <param name="resources">Current resources.</param>
    /// <param name="wasDefault">Ignored. Default-device aliases are detected by the resource lookup.</param>
    [Obsolete("Use Create(colorSpace, resources) instead.")]
    public static PDColorSpace Create(COSBase? colorSpace, PDResources? resources, bool wasDefault)
        => Create(colorSpace, resources);

    public static PDColorSpace Create(COSBase? colorSpace, PDResources? resources)
    {
        if (colorSpace is null)
        {
            throw new IOException("Color space is null");
        }

        if (colorSpace is COSObject cosObject)
        {
            ResourceCache? cache = resources?.GetResourceCache();
            PDColorSpace? cached = cache?.GetColorSpace(cosObject);
            if (cached is not null)
            {
                return cached;
            }
            PDColorSpace resolved = Create(cosObject.GetObject(), resources);
            if (resolved is not PDPattern)
            {
                cache?.Put(cosObject, resolved);
            }
            return resolved;
        }

        if (colorSpace is COSName name)
        {
            PDColorSpace? device = name.GetName() switch
            {
                "DeviceGray" or "G" => PDDeviceGray.Instance,
                "DeviceRGB" or "RGB" => PDDeviceRGB.Instance,
                "DeviceCMYK" or "CMYK" => PDDeviceCMYK.Instance,
                _ => null
            };
            if (device is not null)
            {
                if (resources is not null)
                {
                    COSName defaultName = COSName.GetPDFName("Default" + device.GetName()[6..]);
                    if (resources.HasColorSpace(defaultName) && !resources.IsCreatingColorSpace(defaultName))
                    {
                        PDColorSpace replacement = resources.GetColorSpace(defaultName);
                        if (replacement is PDLab or PDIndexed or PDPattern)
                        {
                            throw new IOException($"Invalid default colorSpace: {replacement.GetName()}");
                        }
                        return replacement;
                    }
                }
                return device;
            }
            if (name.Equals(Pattern)) return new PDPattern(resources);
            if (resources is not null && resources.HasColorSpace(name)) return resources.GetColorSpace(name);
            throw new IOException($"Unknown color space: {name.GetName()}");
        }

        if (colorSpace is COSArray array)
        {
            if (array.IsEmpty())
            {
                throw new IOException("Colorspace array is empty");
            }

            if (array.GetObject(0) is not COSName kind)
            {
                throw new IOException("First element in colorspace array must be a name");
            }

            if (kind.Equals(CalGray)) return new PDCalGray(array);
            if (kind.Equals(CalRGB)) return new PDCalRGB(array);
            if (kind.Equals(Lab)) return new PDLab(array);
            if (kind.Equals(ICCBased)) return PDICCBased.Create(array, resources);
            if (kind.Equals(Indexed)) return new PDIndexed(array, resources);
            if (kind.Equals(Separation)) return new PDSeparation(array, resources);
            if (kind.Equals(DeviceN)) return new PDDeviceN(array, resources);
            if (kind.Equals(Pattern))
            {
                if (array.Size() <= 1)
                {
                    return new PDPattern(resources);
                }
                COSBase? underlying = array.GetObject(1);
                if (underlying is COSArray nested && nested.Size() > 0 && Pattern.Equals(nested.GetObject(0)))
                {
                    throw new IOException("Illegal underlying colour space for Pattern: Pattern");
                }
                PDColorSpace baseColorSpace = Create(array.Get(1), resources);
                if (baseColorSpace is PDPattern)
                {
                    throw new IOException("Illegal underlying colour space for Pattern: Pattern");
                }
                return new PDPattern(resources, baseColorSpace);
            }
            if (kind.Equals(DeviceGray) || kind.Equals(DeviceRGB) || kind.Equals(DeviceCMYK))
            {
                return Create(kind, resources);
            }

            throw new IOException($"Invalid color space kind: {kind.GetName()}");
        }

        if (colorSpace is COSDictionary dictionary && dictionary.ContainsKey(COSName.COLORSPACE))
        {
            COSBase? underlying = dictionary.GetDictionaryObject(COSName.COLORSPACE);
            if (ReferenceEquals(underlying, dictionary))
            {
                throw new IOException("Recursive color space dictionary");
            }
            return Create(underlying, resources);
        }

        throw new IOException($"Expected a name or array but got: {colorSpace.GetType().Name}");
    }

    public abstract string GetName();

    public abstract int GetNumberOfComponents();

    public abstract float[] GetDefaultDecode(int bitsPerComponent);

    public abstract PDColor GetInitialColor();

    public abstract float[] ToRGB(float[] value);

    internal virtual bool TryConvertToRgb8(byte[] samples, int width, int height, out byte[] rgb)
    {
        rgb = [];
        return false;
    }

    internal virtual bool SupportsBatchConversion => false;

    public virtual COSBase GetCOSObject() => _cosObject;

    protected static float Clamp(float value)
    {
        return Math.Max(0f, Math.Min(1f, value));
    }
}
