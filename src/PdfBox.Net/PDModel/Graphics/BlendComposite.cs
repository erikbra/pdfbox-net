/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/graphics/blend/BlendComposite.java
 * PDFBOX_SOURCE_COMMIT: eeb5d611e0cea8beac3d7025a4dbccbef51d5caf
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: eeb5d611e0cea8beac3d7025a4dbccbef51d5caf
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

namespace PdfBox.Net.PDModel.Graphics;

public sealed class BlendComposite
{
    private static ILogger<BlendComposite> LOG => PdfBoxLogging.CreateLogger<BlendComposite>();

    private BlendComposite(BlendMode blendMode, float constantAlpha)
    {
        BlendMode = blendMode;
        ConstantAlpha = constantAlpha;
    }

    public BlendMode BlendMode { get; }

    public float ConstantAlpha { get; }

    public static BlendComposite GetInstance(BlendMode blendMode, float constantAlpha)
    {
        if (constantAlpha < 0)
        {
            LOG.LogWarning("using 0 instead of incorrect Alpha {Alpha}", constantAlpha);
        }
        else if (constantAlpha > 1)
        {
            LOG.LogWarning("using 1 instead of incorrect Alpha {Alpha}", constantAlpha);
        }
        return new BlendComposite(blendMode, Clamp01(constantAlpha));
    }

    public float Compose(
        ReadOnlySpan<float> src,
        float srcAlpha,
        ReadOnlySpan<float> dst,
        float dstAlpha,
        Span<float> result,
        bool subtractive = false)
    {
        return ComposeCore(src, srcAlpha, dst, dstAlpha, result, subtractive, isolatedCmyk: false);
    }

    internal float ComposeIsolatedCmyk(
        ReadOnlySpan<float> src,
        float srcAlpha,
        ReadOnlySpan<float> dst,
        float dstAlpha,
        Span<float> result)
    {
        return ComposeCore(src, srcAlpha, dst, dstAlpha, result, subtractive: true, isolatedCmyk: true);
    }

    private float ComposeCore(
        ReadOnlySpan<float> src,
        float srcAlpha,
        ReadOnlySpan<float> dst,
        float dstAlpha,
        Span<float> result,
        bool subtractive,
        bool isolatedCmyk)
    {
        if (src.Length != dst.Length)
        {
            throw new ArgumentException("Source and destination component counts must match.");
        }

        if (result.Length < dst.Length)
        {
            throw new ArgumentException("Result span must be at least as large as the destination component count.");
        }

        if (!BlendMode.IsSeparableBlendMode() && src.Length < 3)
        {
            throw new ArgumentException("Non-separable blend modes require at least three color components.");
        }

        srcAlpha = Clamp01(srcAlpha) * ConstantAlpha;
        dstAlpha = Clamp01(dstAlpha);

        float resultAlpha = dstAlpha + srcAlpha - (srcAlpha * dstAlpha);
        float srcAlphaRatio = resultAlpha > 0f ? srcAlpha / resultAlpha : 0f;

        if (BlendMode.IsSeparableBlendMode())
        {
            for (int i = 0; i < dst.Length; i++)
            {
                float srcValue = Clamp01(src[i]);
                float dstValue = Clamp01(dst[i]);
                if (subtractive)
                {
                    srcValue = 1f - srcValue;
                    dstValue = 1f - dstValue;
                }

                float value = BlendMode.BlendChannel(srcValue, dstValue);
                value = srcValue + dstAlpha * (value - srcValue);
                value = dstValue + srcAlphaRatio * (value - dstValue);

                if (subtractive)
                {
                    value = 1f - value;
                }

                result[i] = Clamp01(value);
            }
        }
        else
        {
            Span<float> sourceBlend = stackalloc float[3];
            Span<float> backdropBlend = stackalloc float[3];
            for (int i = 0; i < 3; i++)
            {
                sourceBlend[i] = subtractive ? 1f - Clamp01(src[i]) : Clamp01(src[i]);
                backdropBlend[i] = subtractive ? 1f - Clamp01(dst[i]) : Clamp01(dst[i]);
            }

            Span<float> blendResult = stackalloc float[3];
            BlendMode.Blend(sourceBlend, backdropBlend, blendResult);

            for (int i = 0; i < 3; i++)
            {
                float srcValue = sourceBlend[i];
                float dstValue = backdropBlend[i];
                float value = Clamp01(blendResult[i]);
                value = srcValue + dstAlpha * (value - srcValue);
                value = dstValue + srcAlphaRatio * (value - dstValue);
                if (subtractive)
                {
                    value = 1f - value;
                }

                result[i] = Clamp01(value);
            }

            if (isolatedCmyk && dst.Length == 4)
            {
                // ISO 32000-1, 11.3.5–6. Only the overlapping portion takes
                // the blend's K. A transparent backdrop leaves the source K intact.
                float sourceBlack = Clamp01(src[3]);
                float backdropBlack = Clamp01(dst[3]);
                float blendedBlack = BlendMode == BlendMode.LUMINOSITY ? sourceBlack : backdropBlack;
                float value = sourceBlack + dstAlpha * (blendedBlack - sourceBlack);
                result[3] = Clamp01(backdropBlack + srcAlphaRatio * (value - backdropBlack));
            }
            else
            {
                for (int i = 3; i < dst.Length; i++)
                {
                    result[i] = Clamp01(dst[i]);
                }
            }
        }

        return resultAlpha;
    }

    private static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);
}
