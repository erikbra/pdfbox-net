/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/graphics/image/SampledImageReader.java
 * PDFBOX_SOURCE_COMMIT: 7e9effef313cb0ff091e741d7d4aa58c3b1ecdbf
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: 7e9effef313cb0ff091e741d7d4aa58c3b1ecdbf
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

namespace PdfBox.Net.PDModel.Graphics.Image;

using System.Globalization;
using PdfBox.Net.COS;
using PdfBox.Net.Filter;
using PdfBox.Net.PDModel.Graphics.Color;

/// <summary>
/// Reads a sampled image (raster) from a PDImage.
/// </summary>
/// <remarks>
/// Unpacks 1- to 8-bit components into an interleaved RGB byte array.
/// </remarks>
internal sealed class SampledImageReader
{
    private static ILogger<SampledImageReader> LOG => PdfBoxLogging.CreateLogger<SampledImageReader>();

    internal const string SyspropImageSize = "org.apache.pdfbox.pdmodel.graphics.image.maximagesize";

    private SampledImageReader()
    {
    }

    /// <summary>
    /// Returns a raster representation of the given image XObject.
    /// </summary>
    public static byte[] GetRGBImage(PDImageXObject image)
    {
        ArgumentNullException.ThrowIfNull(image);
        // Check declared dimensions before invoking filters, then check any repaired values below.
        PDColorSpace declaredColorSpace = image.GetColorSpace();
        if (image.GetWidth() > 0 && image.GetHeight() > 0)
        {
            CheckRasterSize(image.GetWidth(), image.GetHeight(), declaredColorSpace.GetNumberOfComponents());
        }
        (byte[] data, DecodeResult decodeResult) = image.DecodeImageData();
        COSDictionary decodeParameters = decodeResult.GetParameters();
        PDColorSpace colorSpace = decodeResult.GetJPXColorSpace() as PDColorSpace ?? declaredColorSpace;

        int width = decodeParameters.GetInt(COSName.WIDTH, image.GetWidth());
        int height = decodeParameters.GetInt(COSName.HEIGHT, image.GetHeight());
        CheckRasterSize(width, height, colorSpace.GetNumberOfComponents());
        return GetRGBImage(
            width,
            height,
            decodeParameters.GetInt(COSName.BITS_PER_COMPONENT, image.GetBitsPerComponent()),
            colorSpace,
            data,
            decodeParameters.GetCOSArray(COSName.DECODE) ?? image.GetCOSObject()?.GetCOSArray(COSName.DECODE));
    }

    /// <summary>
    /// Returns a raster representation of the given image.
    /// </summary>
    public static byte[] GetRGBImage(PDImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        int width = image.GetWidth();
        int height = image.GetHeight();
        PDColorSpace colorSpace = image.GetColorSpace();
        CheckRasterSize(width, height, colorSpace.GetNumberOfComponents());
        return GetRGBImage(width, height, image.GetBitsPerComponent(), colorSpace, image.GetData(), image.GetDecode());
    }

    private static byte[] GetRGBImage(
        int width,
        int height,
        int bitsPerComponent,
        PDColorSpace colorSpace,
        byte[] imageData,
        COSArray? decodeArray)
    {
        if (bitsPerComponent <= 0)
        {
            throw new IOException("image bits per component must be positive");
        }

        if (imageData.Length == 0)
        {
            throw new IOException("Image stream is empty");
        }

        if (bitsPerComponent > 8)
        {
            throw new NotSupportedException(
                $"SampledImageReader.GetRGBImage supports 1- to 8-bit images, not {bitsPerComponent}-bit images.");
        }

        return FromPackedSamples(colorSpace, imageData, width, height, bitsPerComponent, decodeArray);
    }

    private static void CheckRasterSize(int width, int height, int components)
    {
        if (width <= 0 || height <= 0 || components <= 0)
        {
            throw new IOException("image width, height and component count must be positive");
        }

        string? setting = Environment.GetEnvironmentVariable(SyspropImageSize);
        long maxBytes = long.TryParse(setting, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture,
            out long parsed) && parsed > 0 ? parsed : 1_000_000_000L;

        // Bound both the source raster and the native RGB output, including packed grayscale.
        // Divide before multiplying by the component count to avoid overflowing even a long.
        int channels = Math.Max(3, components);
        long pixels = (long)width * height;
        if (pixels > maxBytes / channels)
        {
            throw new IOException($"Image storage size ({width} x {height} x {channels}) larger than {maxBytes}; " +
                $"increase {SyspropImageSize} to override");
        }
        if (pixels > Array.MaxLength / channels)
        {
            throw new IOException("Image storage size exceeds the maximum .NET array length");
        }
    }

    private static byte[] FromPackedSamples(
        PDColorSpace colorSpace,
        byte[] imageData,
        int width,
        int height,
        int bitsPerComponent,
        COSArray? decodeArray)
    {
        int components = colorSpace.GetNumberOfComponents();
        long rowBits = (long)width * components * bitsPerComponent;
        int rowBytes = (int)((rowBits + 7) / 8);
        int expectedLength = checked(rowBytes * height);
        if (imageData.Length < expectedLength)
        {
            LOG.LogWarning("premature EOF, image will be incomplete");
            throw new IOException($"Image stream ended before all {bitsPerComponent}-bit samples were available.");
        }
        if (LOG.IsEnabled(LogLevel.Debug) && imageData.Length != expectedLength)
        {
            LOG.LogDebug("Tried reading {ExpectedBytes} bytes but only {ActualBytes} bytes read",
                expectedLength, imageData.Length);
        }

        bool isIndexed = colorSpace is PDIndexed;
        float sampleMax = (1 << bitsPerComponent) - 1f;
        float[] decode = GetDecodeArray(colorSpace, bitsPerComponent, components, decodeArray);
        byte[] rgb = new byte[checked(width * height * 3)];
        float[] componentValues = new float[components];
        int dst = 0;
        for (int y = 0; y < height; y++)
        {
            long bitOffset = (long)y * rowBytes * 8;
            for (int x = 0; x < width; x++)
            {
                for (int component = 0; component < components; component++)
                {
                    int sample = ReadBits(imageData, bitOffset, bitsPerComponent);
                    bitOffset += bitsPerComponent;
                    float dMin = decode[component * 2];
                    float dMax = decode[(component * 2) + 1];
                    float decoded = dMin + (sample * ((dMax - dMin) / sampleMax));
                    componentValues[component] = isIndexed
                        ? MathF.Round(decoded)
                        : decoded;
                }

                float[] converted = colorSpace.ToRGB(componentValues);
                rgb[dst++] = ToByte(converted, 0);
                rgb[dst++] = ToByte(converted, 1);
                rgb[dst++] = ToByte(converted, 2);
            }
        }

        return rgb;
    }

    private static int ReadBits(byte[] data, long bitOffset, int count)
    {
        int value = 0;
        for (int i = 0; i < count; i++)
        {
            long absoluteBit = bitOffset + i;
            int bit = (data[absoluteBit / 8] >> (7 - (int)(absoluteBit % 8))) & 1;
            value = (value << 1) | bit;
        }

        return value;
    }

    private static float[] GetDecodeArray(PDColorSpace colorSpace, int bitsPerComponent, int components, COSArray? decodeArray)
    {
        if (decodeArray is not null && decodeArray.Size() >= components * 2)
        {
            float[] decode = new float[components * 2];
            for (int i = 0; i < decode.Length; i++)
            {
                if (decodeArray.GetObject(i) is not COSNumber number)
                {
                    LOG.LogError("decode array {DecodeArray} not compatible with color space, using default",
                        decodeArray);
                    return colorSpace.GetDefaultDecode(bitsPerComponent);
                }

                decode[i] = number.FloatValue();
            }

            return decode;
        }

        if (decodeArray is not null)
        {
            LOG.LogError("decode array {DecodeArray} not compatible with color space, using default",
                decodeArray);
        }

        return colorSpace.GetDefaultDecode(bitsPerComponent);
    }

    private static byte ToByte(float[] values, int index)
    {
        float value = index < values.Length ? values[index] : 0f;
        return (byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);
    }
}
