/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/rendering/TilingPaintFactory.java
 * PDFBOX_SOURCE_COMMIT: aba442860ed4f9f99f9e52e78e34bb23570c2390
 * PORT_MODE: mechanical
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

using Microsoft.Extensions.Logging;
using PdfBox.Net.COS;
using PdfBox.Net.Logging;
using PdfBox.Net.PDModel.Graphics.Color;
using PdfBox.Net.PDModel.Graphics.Patterns;
using PdfBox.Net.Util;

namespace PdfBox.Net.Rendering;

internal class TilingPaintFactory
{
    private readonly SkiaPageDrawerPeer _drawer;
    private readonly Dictionary<TilingPaintParameter, WeakReference<IPaint>> _weakCache = [];
    private int _hits;
    private int _misses;

    internal TilingPaintFactory(SkiaPageDrawerPeer drawer)
    {
        _drawer = drawer;
    }

    /// <summary>Creates a tiling paint or returns a cached paint for the same parameters.</summary>
    internal IPaint Create(PDTilingPattern pattern, PDColorSpace? colorSpace, PDColor? color, AffineTransform xform)
    {
        TilingPaintParameter parameter = new(_drawer.GetInitialMatrix(), pattern.GetCOSObject(), colorSpace, color, xform);
        if (_weakCache.TryGetValue(parameter, out WeakReference<IPaint>? weakReference) && weakReference.TryGetTarget(out IPaint? cached))
        {
            _hits++;
            return cached;
        }

        _misses++;
        IPaint paint = new TilingPaint(_drawer, pattern, colorSpace, color, xform);
        _weakCache[parameter] = new WeakReference<IPaint>(paint);
        return paint;
    }

    internal string GetStatistic()
    {
        return _hits == 0 && _misses == 0 ? string.Empty : $"hits: {_hits}, misses: {_misses}";
    }

    private sealed record TilingPaintParameter(
        Matrix Matrix, COSDictionary PatternDict, PDColorSpace? ColorSpace, PDColor? Color, AffineTransform Xform)
    {
        public bool Equals(TilingPaintParameter? other)
        {
            return other is not null && Equals(Matrix, other.Matrix) && Equals(PatternDict, other.PatternDict) &&
                Equals(ColorSpace, other.ColorSpace) && Equals(Xform, other.Xform) &&
                (ReferenceEquals(Color, other.Color) ||
                    (Color is not null && other.Color is not null &&
                        Equals(Color.GetPatternName(), other.Color.GetPatternName()) &&
                        Color.GetComponents().AsSpan().SequenceEqual(other.Color.GetComponents())));
        }

        public override int GetHashCode()
        {
            HashCode hash = new();
            hash.Add(Matrix);
            hash.Add(PatternDict);
            hash.Add(ColorSpace);
            hash.Add(Xform);
            if (Color is not null)
            {
                hash.Add(Color.GetPatternName());
                foreach (float component in Color.GetComponents())
                {
                    hash.Add(component);
                }
            }

            return hash.ToHashCode();
        }
    }
}
