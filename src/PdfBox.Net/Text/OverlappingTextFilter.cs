/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/text/OverlappingTextFilter.java
 * PDFBOX_SOURCE_COMMIT: a691def8b22896e8f1da490dc7ea4ab57b3459a4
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

namespace PdfBox.Net.Text;

/// <summary>
/// Detects text drawn more than once at almost the same position, for example when Word
/// paints the same character several times with a small offset to make it look bold.
/// </summary>
/// <remarks>
/// Accepted positions are stored per Unicode string and sorted by X and Y for range queries.
/// Positions are page coordinates, so call <see cref="Clear"/> before processing a new page.
/// </remarks>
internal sealed class OverlappingTextFilter
{
    private readonly record struct XPosition(float X, SortedSet<float>? YPositions = null);

    private static readonly IComparer<XPosition> XComparer =
        Comparer<XPosition>.Create(static (left, right) => left.X.CompareTo(right.X));

    private readonly Dictionary<string, SortedSet<XPosition>> _characterListMapping = new();

    /// <summary>
    /// Keeps text unless identical text was accepted earlier at about the same position.
    /// Accepted text is recorded for later comparisons.
    /// </summary>
    /// <param name="text">The text to check.</param>
    /// <returns><see langword="true"/> if the text is kept.</returns>
    internal bool Accept(TextPosition text)
    {
        string textCharacter = text.GetUnicode();
        if (string.IsNullOrEmpty(textCharacter))
        {
            return true;
        }

        float textX = text.GetX();
        float textY = text.GetY();
        if (!float.IsFinite(textX) || !float.IsFinite(textY))
        {
            return true;
        }

        if (!_characterListMapping.TryGetValue(textCharacter, out SortedSet<XPosition>? sameTextCharacters))
        {
            sameTextCharacters = new SortedSet<XPosition>(XComparer);
            _characterListMapping.Add(textCharacter, sameTextCharacters);
        }

        // Text counts as overlapping if it is within a third of the average character width.
        float tolerance = text.GetWidth() / textCharacter.Length / 3.0f;
        if (HasOverlap(sameTextCharacters, textX, textY, tolerance))
        {
            return false;
        }

        if (sameTextCharacters.TryGetValue(new XPosition(textX), out XPosition existing))
        {
            existing.YPositions!.Add(textY);
        }
        else
        {
            sameTextCharacters.Add(new XPosition(textX, [textY]));
        }

        return true;
    }

    private static bool HasOverlap(SortedSet<XPosition> positions, float x, float y, float tolerance)
    {
        if (!float.IsFinite(tolerance) || tolerance <= 0f)
        {
            return false;
        }

        // SortedSet views include both endpoints. Use the previous representable value to
        // retain Java's exclusive upper bound.
        float minX = x - tolerance;
        float maxX = MathF.BitDecrement(x + tolerance);
        float minY = y - tolerance;
        float maxY = MathF.BitDecrement(y + tolerance);
        if (minX > maxX || minY > maxY)
        {
            return false;
        }

        foreach (XPosition position in positions.GetViewBetween(new XPosition(minX), new XPosition(maxX)))
        {
            // Probing the first element avoids counting every entry in the view.
            using SortedSet<float>.Enumerator matches = position.YPositions!.GetViewBetween(minY, maxY).GetEnumerator();
            if (matches.MoveNext())
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Forgets all text positions seen so far.
    /// </summary>
    internal void Clear()
    {
        _characterListMapping.Clear();
    }
}
