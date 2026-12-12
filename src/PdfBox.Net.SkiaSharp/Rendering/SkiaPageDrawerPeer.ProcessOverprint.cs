/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 * Rendering hooks now backed by SkiaSharp.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/rendering/PageDrawer.java
 * PDFBOX_SOURCE_COMMIT: aba442860ed4f9f99f9e52e78e34bb23570c2390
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
using PdfBox.Net.PDModel.Graphics;
using PdfBox.Net.PDModel.Graphics.Color;
using PdfBox.Net.PDModel.Graphics.Shading;
using PdfBox.Net.PDModel.Graphics.State;
using SkiaSharp;

namespace PdfBox.Net.Rendering;

internal partial class SkiaPageDrawerPeer
{
    private readonly List<ProcessPaint> _processPaints = [];
    private readonly Dictionary<COSDictionary, bool> _overprintResources = [];
    private Graphics2D? _pageGraphics;

    private void ClearProcessPaints()
    {
        foreach (ProcessPaint paint in _processPaints) paint.Outline?.Dispose();
        _processPaints.Clear();
    }

    private readonly record struct ProcessPixel(int X, int Y, SKColor Color);

    // A NaN component means the paint does not write this plate. Keep the original
    // floats until after applying the write mask: very small nonzero inks still write.
    private sealed record ProcessPaint(int Left, int Top, int Width, byte[] Coverage, float[] Ink, SKPath? Outline)
    {
        internal int Size => Coverage.Length + Ink.Length * sizeof(float) + (Outline?.PointCount ?? 0) * 16;

        internal bool Intersects(ProcessPaint other) =>
            Left < other.Left + other.Width && other.Left < Left + Width &&
            Top < other.Top + other.Coverage.Length / other.Width && other.Top < Top + Coverage.Length / Width;

        internal ReadOnlySpan<float> InkAt(int x, int y) =>
            Ink.Length == 4 ? Ink : Ink.AsSpan(((y - Top) * Width + x - Left) * 4, 4);

        internal byte CoverageAt(int x, int y)
        {
            x -= Left;
            y -= Top;
            return (uint)x < Width && (uint)y < Coverage.Length / Width ? Coverage[y * Width + x] : (byte)0;
        }
    }

    private bool MayOverprint()
    {
        if (!ReferenceEquals(_graphics, _pageGraphics) || GetResources() is not { } resources)
        {
            return false;
        }

        COSDictionary dictionary = resources.GetCOSObject();
        if (!_overprintResources.TryGetValue(dictionary, out bool enabled))
        {
            COSDictionary? group = ((COSDictionary)Page.GetCOSObject()).GetCOSDictionary(COSName.GetPDFName("Group"));
            enabled = (group is null || (!group.GetBoolean(COSName.K, false) &&
                        group.GetDictionaryObject(COSName.CS) is COSName name && name.GetName() == "DeviceCMYK")) &&
                resources.GetExtGStateNames().Any(key => resources.GetExtGState(key) is { } state &&
                    (state.GetStrokingOverprintControl() || state.GetNonStrokingOverprintControl()));
            _overprintResources[dictionary] = enabled;
        }
        return enabled;
    }

    private bool IsOpaqueProcessImage(COSDictionary? dictionary, Func<PDColorSpace> getColorSpace)
    {
        if (_processPaints.Count == 0 || dictionary is null || dictionary.ContainsKey("Mask") ||
            dictionary.ContainsKey(COSName.SMASK) || dictionary.GetInt(COSName.SMASK_IN_DATA, 0) != 0 ||
            !GetGraphicsState().IsNonStrokingOverprint())
        {
            return false;
        }
        try
        {
            PDColorSpace space = getColorSpace();
            return space is PDDeviceCMYK || space is PDIndexed indexed && indexed.GetBaseColorSpace() is PDDeviceCMYK;
        }
        catch (Exception ex) when (IsRecoverableRenderingException(ex))
        {
            return false;
        }
    }

    private static int ProcessPlate(string name) => name switch
    {
        "Cyan" => 0, "Magenta" => 1, "Yellow" => 2, "Black" => 3, _ => -1
    };

    private bool TryDrawProcessGradient(SKCanvas canvas, PDShadingType3 shading, SKRect bounds,
        SKPaint paint, SKPaint shape)
    {
        PDGraphicsState state = GetGraphicsState();
        if (state.GetBlendMode() != BlendMode.NORMAL || state.GetSoftMask() is not null ||
            state.GetNonStrokeAlphaConstant() != 1f || !MayOverprint() ||
            shading.GetColorSpace() is not PDDeviceN space ||
            space.GetAlternateColorSpace() is not PDDeviceCMYK ||
            shading.GetExtend() is not { } extend || extend.Size() != 2 ||
            extend.GetObject(0) != COSBoolean.TRUE || extend.GetObject(1) != COSBoolean.TRUE ||
            shading.GetCoords()?.ToFloatArray() is not { Length: 6 } coords ||
            coords[0] != coords[3] || coords[1] != coords[4] || coords[2] != 0 || coords[5] <= 0 ||
            !canvas.TotalMatrix.TryInvert(out SKMatrix toCanvas) ||
            !ToCanvasMatrix(state.GetCurrentTransformationMatrix()).TryInvert(out SKMatrix toLocal) ||
            coords.Any(v => !float.IsFinite(v)))
        {
            return false;
        }

        int[] plates = space.GetColorantNames().Select(ProcessPlate).ToArray();
        if (plates.Length is < 1 or > 4 || plates.Contains(-1) || plates.Distinct().Count() != plates.Length)
        {
            return false;
        }

        // DeviceN writes its declared plates, including zeros, in both modes.
        // Use the same function and CMYK conversion for the surround and inset.
        float[] domain = shading.GetDomain()?.ToFloatArray() ?? [0, 1];
        if (domain.Length != 2 || !float.IsFinite(domain[0]) || !float.IsFinite(domain[1])) return false;
        bool preserve = state.IsNonStrokingOverprint();
        void Sample(int x, int y, Span<float> ink)
        {
            SKPoint point = toLocal.MapPoint(toCanvas.MapPoint(x + 0.5f, y + 0.5f));
            float dx = point.X - coords[0];
            float dy = point.Y - coords[1];
            float t = Math.Min(1f, MathF.Sqrt(dx * dx + dy * dy) / coords[5]);
            float[] values = shading.EvalFunction(float.Lerp(domain[0], domain[1], t));
            if (values.Length != plates.Length || values.Any(value => !float.IsFinite(value)))
            {
                throw new InvalidOperationException("Invalid DeviceN sample.");
            }
            if (preserve) ink.Fill(float.NaN);
            for (int i = 0; i < plates.Length; i++) ink[plates[i]] = Math.Clamp(values[i], 0f, 1f);
        }

        using SKPathBuilder builder = new();
        builder.AddRect(bounds);
        using SKPath path = builder.Detach();
        List<ProcessPixel>? edges;
        try
        {
            if (!PrepareProcessSource(canvas, path, paint, shape, out edges, sample: Sample)) return false;
        }
        catch (Exception ex) when (IsRecoverableRenderingException(ex))
        {
            return false;
        }
        DrawWithCurrentClipCore(canvas, c => c.DrawRect(bounds, paint));
        DrawProcessPixels(canvas, edges);
        return true;
    }

    private static float[]? GetProcessInks(PDColor color, bool overprint, int mode)
    {
        float[] components = color.GetComponents();
        if (color.GetColorSpace() is PDDeviceCMYK && components.Length == 4)
        {
            for (int i = 0; i < 4; i++)
            {
                float ink = Math.Clamp(components[i], 0f, 1f);
                components[i] = overprint && mode == 1 && ink == 0f ? float.NaN : ink;
            }
            return components;
        }

        if (overprint && color.GetColorSpace() is PDSeparation separation && components.Length == 1)
        {
            int plate = ProcessPlate(separation.GetColorantName());
            if (plate >= 0)
            {
                float[] inks = [float.NaN, float.NaN, float.NaN, float.NaN];
                inks[plate] = Math.Clamp(components[0], 0f, 1f);
                return inks;
            }
        }
        return null;
    }

    private static void DrawProcessPixels(SKCanvas canvas, List<ProcessPixel>? edges)
    {
        if (edges is null) return;
        // Each resolved pixel includes the portions outside the current shape
        // and its PDF clip. Replace the whole pixel without another AA pass.
        canvas.Save();
        try
        {
            canvas.ResetMatrix();
            using SKPaint pixel = new() { BlendMode = SKBlendMode.Src };
            foreach (ProcessPixel edge in edges)
            {
                pixel.Color = edge.Color;
                canvas.DrawRect(edge.X, edge.Y, 1, 1, pixel);
            }
        }
        finally
        {
            canvas.Restore();
        }
    }

    private bool PrepareProcessPaint(SKCanvas canvas, SKPath path, SKPaint paint, SKPaint shape, PDColor color,
        out List<ProcessPixel>? edges)
    {
        edges = null;
        PDGraphicsState state = GetGraphicsState();
        bool stroke = paint.Style == SKPaintStyle.Stroke;
        // An all-zero dash pattern suppresses the stroke in CreateSkiaPaint.
        if (stroke && paint.Color.Alpha == 0) return true;
        if (color.GetColorSpace() is not (PDDeviceCMYK or PDSeparation) ||
            state.GetBlendMode() != BlendMode.NORMAL || state.GetSoftMask() is not null ||
            (stroke ? state.GetAlphaConstant() : state.GetNonStrokeAlphaConstant()) != 1f ||
            !MayOverprint() ||
            GetProcessInks(color, stroke ? state.IsOverprint() : state.IsNonStrokingOverprint(),
                state.GetOverprintMode()) is not { } ink)
        {
            if (_processPaints.Count > 0)
            {
                if (stroke) PrepareProcessSource(canvas, path, paint, shape, out _);
                else InvalidateProcessPaints(ProcessBounds(canvas, path, paint));
            }
            return true;
        }

        // No process plate is written by DeviceCMYK white in OPM 1, even
        // when the preceding content has no retained process samples.
        if (ink.All(float.IsNaN))
        {
            return false;
        }

        PrepareProcessSource(canvas, path, paint, shape, out edges, ink: ink);
        return true;
    }

    private static SKRect ProcessBounds(SKCanvas canvas, SKPath path, SKPaint paint)
    {
        SKRect bounds = path.Bounds;
        if (paint.Style == SKPaintStyle.Stroke)
        {
            float padding = paint.StrokeWidth * Math.Max(1f, paint.StrokeMiter);
            bounds.Inflate(padding, padding);
        }
        bounds = canvas.TotalMatrix.MapRect(bounds);
        bounds.Inflate(1, 1);
        return bounds;
    }

    private void InvalidateProcessPaints(SKRect bounds, byte[]? coverage = null)
    {
        // Large borders often surround unrelated content. For a stroke or
        // clipped image invalidate just the pixels touched by the actual mask.
        foreach (ProcessPaint prior in _processPaints)
        {
            int left = Math.Max(0, (int)MathF.Floor(bounds.Left) - prior.Left);
            int right = Math.Min(prior.Width, (int)MathF.Ceiling(bounds.Right) - prior.Left);
            if (left >= right) continue;
            int top = Math.Max(0, (int)MathF.Floor(bounds.Top) - prior.Top);
            int bottom = Math.Min(prior.Coverage.Length / prior.Width, (int)MathF.Ceiling(bounds.Bottom) - prior.Top);
            for (int y = top; y < bottom; y++)
            {
                Span<byte> row = prior.Coverage.AsSpan(y * prior.Width + left, right - left);
                if (coverage is null)
                {
                    row.Clear();
                    continue;
                }
                int start = (prior.Top + y - (int)bounds.Top) * (int)bounds.Width + prior.Left + left - (int)bounds.Left;
                for (int x = 0; x < row.Length; x++)
                {
                    if (coverage[start + x] != 0) row[x] = 0;
                }
            }
        }
    }

    private bool PrepareProcessSource(SKCanvas canvas, SKPath path, SKPaint paint, SKPaint shape,
        out List<ProcessPixel>? edges, float[]? ink = null, Action<int, int, Span<float>>? sample = null,
        Action<SKCanvas>? drawImage = null)
    {
        edges = null;
        // Rasterize the same path, stroke and clips at the actual output resolution.
        // Limit retained masks to a bounded recent history. Missing backdrop samples
        // fall back to normal rendering; never infer CMYK from rendered RGB.
        SKMatrix matrix = canvas.TotalMatrix;
        SKRect bounds = ProcessBounds(canvas, path, paint);
        SKRectI clip = canvas.DeviceClipBounds;
        if (sample is not null || drawImage is not null)
        {
            canvas.Save();
            try
            {
                ApplyCurrentClip(canvas);
                clip = canvas.DeviceClipBounds;
            }
            finally
            {
                canvas.Restore();
            }
        }
        int left = Math.Max(clip.Left, (int)MathF.Floor(bounds.Left));
        int top = Math.Max(clip.Top, (int)MathF.Floor(bounds.Top));
        int width = Math.Min(clip.Right, (int)MathF.Ceiling(bounds.Right)) - left;
        int height = Math.Min(clip.Bottom, (int)MathF.Ceiling(bounds.Bottom)) - top;
        const int maxBytes = 8 * 1024 * 1024;
        matrix.TransX -= left;
        matrix.TransY -= top;
        int maxPixels = sample is null && drawImage is null ? maxBytes - 4 * sizeof(float) : 131072;
        if (width <= 0 || height <= 0 || (long)width * height > maxPixels ||
            !matrix.TryInvert(out SKMatrix inverse))
        {
            InvalidateProcessPaints(bounds);
            return false;
        }

        using SKBitmap mask = new(width, height, SKColorType.Alpha8, SKAlphaType.Premul);
        using (SKCanvas target = new(mask))
        {
            target.SetMatrix(matrix);
            DrawShapeWithCurrentClipCore(target, c => c.DrawPath(path, shape));
            target.Flush();
        }
        byte[] coverage = new byte[width * height];
        ReadOnlySpan<byte> pixels = mask.GetPixelSpan();
        for (int y = 0; y < height; y++)
        {
            pixels.Slice(y * mask.RowBytes, width).CopyTo(coverage.AsSpan(y * width));
        }
        if (sample is not null)
        {
            ink = new float[4 * coverage.Length];
            for (int i = 0; i < coverage.Length; i++)
            {
                if (coverage[i] != 0) sample(left + i % width, top + i / width, ink.AsSpan(i * 4, 4));
            }
        }
        if (ink is null && drawImage is null)
        {
            InvalidateProcessPaints(new SKRect(left, top, left + width, top + height), coverage);
            return true;
        }
        SKPath? outline = path.PointCount <= 8192 ? GetClippedOutline(path, shape, canvas.TotalMatrix) : null;
        int available = maxBytes - coverage.Length - (ink?.Length ?? 0) * sizeof(float);
        if (outline is not null && outline.PointCount > Math.Min(8192, available / 16))
        {
            outline.Dispose();
            outline = null;
        }
        ProcessPaint current = new(left, top, width, coverage, ink ?? [], outline);
        if (drawImage is not null)
        {
            // A sampled process image replaces all four plates, including zeros.
            // Keep the decoder's actual RGB, and never store guessed process inks.
            using (outline)
            {
                edges = ApplyProcessBackdrop(current, paint, matrix, inverse, drawImage: drawImage);
            }
            InvalidateProcessPaints(new SKRect(left, top, left + width, top + height), coverage);
            return true;
        }
        if (sample is not null || (_processPaints.Count > 0 && current.Ink.Any(float.IsNaN)))
        {
            edges = ApplyProcessBackdrop(current, paint, matrix, inverse, gradient: sample is not null);
        }
        while (_processPaints.Count >= 256 || _processPaints.Sum(p => p.Size) + current.Size > maxBytes)
        {
            _processPaints[0].Outline?.Dispose();
            _processPaints.RemoveAt(0);
        }
        _processPaints.Add(current);
        return true;
    }

    private List<ProcessPixel>? ApplyProcessBackdrop(ProcessPaint current, SKPaint paint,
        SKMatrix matrix, SKMatrix inverse, bool gradient = false, Action<SKCanvas>? drawImage = null)
    {
        // Disjoint glyphs must not exhaust the per-pixel replay budget.
        ProcessPaint[] history = _processPaints.Where(current.Intersects).TakeLast(32).ToArray();
        if (history.Length == 0 && !gradient) return null;
        int width = current.Width;
        int height = current.Coverage.Length / width;
        using SKBitmap colors = new(width, height, SKColorType.Bgra8888,
            drawImage is null ? SKAlphaType.Opaque : SKAlphaType.Premul);
        if (drawImage is null && !gradient)
        {
            colors.Erase(paint.Color);
        }
        else
        {
            using SKCanvas target = new(colors);
            target.SetMatrix(matrix);
            if (drawImage is null) target.DrawPaint(paint);
            else drawImage(target);
            target.Flush();
        }
        Dictionary<(float, float, float, float), SKColor> palette = [];
        SKColor GetColor(ReadOnlySpan<float> ink)
        {
            var key = (ink[0], ink[1], ink[2], ink[3]);
            if (!palette.TryGetValue(key, out SKColor rgb))
            {
                int value = SafeToRgb(new PDColor(ink.ToArray(), PDDeviceCMYK.Instance), 0);
                rgb = new SKColor((byte)(value >> 16), (byte)(value >> 8), (byte)value);
                if (palette.Count == 4096) palette.Clear();
                palette[key] = rgb;
            }
            return rgb;
        }

        // Bound point-in-path work as well as the number of corrected pixels.
        int remainingPoints = 1_000_000;
        bool TryResolvePixel(int x, int y, out SKColor resolved)
        {
            resolved = default;
            UInt128 imageMask = 0;
            SKColor imageColor = default;
            Span<float> samples = stackalloc float[SampleCount * 4];
            samples.Fill(float.NaN);
            for (int index = 0; index <= history.Length; index++)
            {
                ProcessPaint layer = index == history.Length ? current : history[index];
                byte alpha = layer.CoverageAt(x, y);
                if (alpha == 0) continue;
                if (alpha != 255 && (layer.Outline is null || (remainingPoints -= layer.Outline.PointCount) < 0))
                    return false;
                UInt128 mask = alpha == 255 ? AllSamples : CoverageMask(layer.Outline!, x, y);
                if (drawImage is not null && index == history.Length)
                {
                    imageColor = colors.GetPixel(x - current.Left, y - current.Top);
                    if (imageColor.Alpha != 255) return false;
                    imageMask = mask;
                    break;
                }
                ReadOnlySpan<float> source = layer.InkAt(x, y);
                for (int i = 0; i < SampleCount; i++)
                {
                    if ((mask & (UInt128.One << i)) == 0) continue;
                    for (int plate = 0; plate < 4; plate++)
                    {
                        if (!float.IsNaN(source[plate])) samples[i * 4 + plate] = source[plate];
                    }
                }
            }

            int red = 0, green = 0, blue = 0;
            for (int i = 0; i < samples.Length; i += 4)
            {
                SKColor rgb = imageColor;
                if ((imageMask & (UInt128.One << (i / 4))) == 0)
                {
                    ReadOnlySpan<float> ink = samples.Slice(i, 4);
                    if (ink.Contains(float.NaN)) return false;
                    rgb = GetColor(ink);
                }
                red += rgb.Red;
                green += rgb.Green;
                blue += rgb.Blue;
            }
            static byte Average(int sum) => (byte)((sum + SampleCount / 2) / SampleCount);
            resolved = new SKColor(Average(red), Average(green), Average(blue));
            return true;
        }

        List<ProcessPixel>? edges = null;
        int remainingPixels = 8192;
        float[] result = new float[4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                byte alpha = current.Coverage[y * width + x];
                if (alpha == 0 || (drawImage is not null && alpha == 255)) continue;
                bool partial = false;
                Array.Fill(result, float.NaN);
                foreach (ProcessPaint prior in history)
                {
                    byte coverage = prior.CoverageAt(current.Left + x, current.Top + y);
                    if (coverage == 0) continue;
                    partial |= coverage != 255;
                    ReadOnlySpan<float> priorInk = prior.InkAt(current.Left + x, current.Top + y);
                    for (int i = 0; i < 4; i++)
                    {
                        if (float.IsNaN(priorInk[i])) continue;
                        result[i] = coverage == 255 ? priorInk[i]
                            : float.Lerp(result[i], priorInk[i], coverage / 255f);
                    }
                }
                if (partial && remainingPixels > 0 && remainingPoints > 0)
                {
                    remainingPixels--;
                    if (TryResolvePixel(current.Left + x, current.Top + y, out SKColor pixel))
                    {
                        (edges ??= []).Add(new ProcessPixel(current.Left + x, current.Top + y, pixel));
                        continue;
                    }
                }
                if (drawImage is not null) continue;
                ReadOnlySpan<float> currentInk = current.InkAt(current.Left + x, current.Top + y);
                for (int i = 0; i < 4; i++)
                {
                    if (!float.IsNaN(currentInk[i])) result[i] = currentInk[i];
                }
                if (!result.AsSpan().Contains(float.NaN)) colors.SetPixel(x, y, GetColor(result));
            }
        }
        if (drawImage is not null) return edges;
        using SKImage image = SKImage.FromBitmap(colors);
        using SKShader shader = image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp,
            new SKSamplingOptions(SKFilterMode.Nearest, SKMipmapMode.None), inverse);
        paint.Shader = shader;
        return edges;
    }
}
