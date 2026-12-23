/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/PDPage.java
 * PDFBOX_SOURCE_COMMIT: bf37c60dfa43cb9fb21497b44a667d091d809084
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: 1a25632d28d3209f46660fc202f41938d359ab58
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
using PdfBox.Net.ContentStream;
using PdfBox.Net.IO;
using PdfBox.Net.Filter;
using PdfBox.Net.PDModel.Annotations;
using PdfBox.Net.PDModel.Common;
using PdfBox.Net.PDModel.Font;
using PdfBox.Net.PDModel.Graphics;
using PdfBox.Net.PDModel.Graphics.Form;
using PdfBox.Net.PDModel.Interactive.Action;
using PdfBox.Net.PDModel.Interactive.Annotation;
using PdfBox.Net.PDModel.Interactive.Measurement;
using PdfBox.Net.PDModel.Interactive.PageNavigation;
using PdfBox.Net.PDModel.Resources;
using PdfBox.Net.Util;

namespace PdfBox.Net.PDModel;

/// <summary>
/// A page in a PDF document.
/// </summary>
/// <remarks>
/// Ported from Apache PDFBox <c>PDPage</c>.
/// </remarks>
public sealed partial class PDPage : COSObjectable, PDContentStream
{
    private static ILogger<PDPage> LOG => PdfBoxLogging.CreateLogger<PDPage>();

    private readonly COSDictionary _page;
    private readonly ResourceCache? _resourceCache;
    private PDRectangle? _mediaBox;

    /// <summary>
    /// Creates a new PDPage instance for embedding, with a size of U.S. Letter (8.5 x 11 inches).
    /// </summary>
    public PDPage()
        : this(PDRectangle.LETTER)
    {
    }

    /// <summary>
    /// Creates a new instance of PDPage for embedding.
    /// </summary>
    /// <param name="mediaBox">The MediaBox of the page.</param>
    public PDPage(PDRectangle mediaBox)
    {
        ArgumentNullException.ThrowIfNull(mediaBox);
        _page = new COSDictionary();
        _page.SetItem(COSName.TYPE, COSName.PAGE);
        _page.SetItem(COSName.MEDIA_BOX, mediaBox.GetCOSArray());
    }

    /// <summary>
    /// Creates a new instance of PDPage for reading.
    /// </summary>
    /// <param name="pageDictionary">A page dictionary in a PDF document.</param>
    public PDPage(COSDictionary pageDictionary)
        : this(pageDictionary, null)
    {
    }

    internal PDPage(COSDictionary pageDictionary, ResourceCache? resourceCache)
    {
        _page = pageDictionary ?? throw new ArgumentNullException(nameof(pageDictionary));
        _resourceCache = resourceCache;
    }

    /// <summary>
    /// Returns the underlying COS dictionary.
    /// </summary>
    /// <returns>The page dictionary.</returns>
    public COSBase GetCOSObject()
    {
        return _page;
    }

    public override bool Equals(object? obj)
    {
        return ReferenceEquals(this, obj) || (obj is PDPage other && _page.Equals(other._page));
    }

    public override int GetHashCode()
    {
        return _page.GetHashCode();
    }

    /// <summary>
    /// A rectangle, expressed in default user space units, defining the boundaries of the physical
    /// medium on which the page is intended to be displayed or printed.
    /// </summary>
    /// <returns>The media box of the page.</returns>
    public PDRectangle GetMediaBox()
    {
        if (_mediaBox is null)
        {
            COSBase? base_ = PDPageTree.GetInheritableAttribute(_page, COSName.MEDIA_BOX);
            if (base_ is COSArray array)
            {
                _mediaBox = new PDRectangle(array);
            }
            else
            {
                LOG.LogDebug("Can't find MediaBox, will use U.S. Letter");
                _mediaBox = PDRectangle.LETTER;
            }
        }

        return _mediaBox;
    }

    /// <summary>
    /// Sets the media box for this page.
    /// </summary>
    /// <param name="mediaBox">The new media box for this page.</param>
    public void SetMediaBox(PDRectangle? mediaBox)
    {
        _mediaBox = mediaBox;
        if (mediaBox is null)
        {
            _page.RemoveItem(COSName.MEDIA_BOX);
        }
        else
        {
            _page.SetItem(COSName.MEDIA_BOX, mediaBox.GetCOSArray());
        }
    }

    /// <summary>
    /// A rectangle, expressed in default user space units, defining the visible region of default
    /// user space. When the page is displayed or printed, its contents are to be clipped (cropped)
    /// to this rectangle.
    /// </summary>
    /// <returns>The crop box of the page.</returns>
    public PDRectangle GetCropBox()
    {
        COSBase? base_ = PDPageTree.GetInheritableAttribute(_page, COSName.CROP_BOX);
        if (base_ is COSArray array)
        {
            return ClipToMediaBox(new PDRectangle(array));
        }

        return GetMediaBox();
    }

    /// <summary>
    /// Sets the CropBox for this page.
    /// </summary>
    /// <param name="cropBox">The new CropBox for this page.</param>
    public void SetCropBox(PDRectangle? cropBox)
    {
        if (cropBox is null)
        {
            _page.RemoveItem(COSName.CROP_BOX);
        }
        else
        {
            _page.SetItem(COSName.CROP_BOX, cropBox.GetCOSArray());
        }
    }

    /// <summary>
    /// A rectangle, expressed in default user space units, defining the region to which the contents
    /// of the page should be clipped when output in a production environment. The default is the
    /// CropBox.
    /// </summary>
    /// <returns>The BleedBox attribute.</returns>
    public PDRectangle GetBleedBox()
    {
        COSArray? bleedBox = _page.GetCOSArray(COSName.BLEED_BOX);
        return bleedBox is not null ? ClipToMediaBox(new PDRectangle(bleedBox)) : GetCropBox();
    }

    /// <summary>
    /// Sets the BleedBox for this page.
    /// </summary>
    /// <param name="bleedBox">The new BleedBox for this page.</param>
    public void SetBleedBox(PDRectangle? bleedBox)
    {
        if (bleedBox is null)
        {
            _page.RemoveItem(COSName.BLEED_BOX);
        }
        else
        {
            _page.SetItem(COSName.BLEED_BOX, bleedBox.GetCOSArray());
        }
    }

    /// <summary>
    /// A rectangle, expressed in default user space units, defining the intended dimensions of the
    /// finished page after trimming. The default is the CropBox.
    /// </summary>
    /// <returns>The TrimBox attribute.</returns>
    public PDRectangle GetTrimBox()
    {
        COSArray? trimBox = _page.GetCOSArray(COSName.TRIM_BOX);
        return trimBox is not null ? ClipToMediaBox(new PDRectangle(trimBox)) : GetCropBox();
    }

    /// <summary>
    /// Sets the TrimBox for this page.
    /// </summary>
    /// <param name="trimBox">The new TrimBox for this page.</param>
    public void SetTrimBox(PDRectangle? trimBox)
    {
        if (trimBox is null)
        {
            _page.RemoveItem(COSName.TRIM_BOX);
        }
        else
        {
            _page.SetItem(COSName.TRIM_BOX, trimBox.GetCOSArray());
        }
    }

    /// <summary>
    /// A rectangle, expressed in default user space units, defining the extent of the page's
    /// meaningful content (including potential white space) as intended by the page's creator. The
    /// default is the CropBox.
    /// </summary>
    /// <returns>The ArtBox attribute.</returns>
    public PDRectangle GetArtBox()
    {
        COSArray? artBox = _page.GetCOSArray(COSName.ART_BOX);
        return artBox is not null ? ClipToMediaBox(new PDRectangle(artBox)) : GetCropBox();
    }

    /// <summary>
    /// Sets the ArtBox for this page.
    /// </summary>
    /// <param name="artBox">The new ArtBox for this page.</param>
    public void SetArtBox(PDRectangle? artBox)
    {
        if (artBox is null)
        {
            _page.RemoveItem(COSName.ART_BOX);
        }
        else
        {
            _page.SetItem(COSName.ART_BOX, artBox.GetCOSArray());
        }
    }

    /// <summary>
    /// Returns the rotation angle in degrees by which the page should be rotated clockwise when
    /// displayed or printed. Valid values in a PDF must be a multiple of 90.
    /// </summary>
    /// <returns>
    /// The rotation angle in degrees in normalized form (0, 90, 180, or 270), or 0 if invalid
    /// or not set at this level.
    /// </returns>
    public int GetRotation()
    {
        COSBase? obj = PDPageTree.GetInheritableAttribute(_page, COSName.ROTATE);
        if (obj is COSNumber number)
        {
            int rotationAngle = number.IntValue();
            if (rotationAngle % 90 == 0)
            {
                return (rotationAngle % 360 + 360) % 360;
            }
        }

        return 0;
    }

    /// <summary>
    /// Sets the rotation for this page.
    /// </summary>
    /// <param name="rotation">The new rotation for this page in degrees.</param>
    public void SetRotation(int rotation)
    {
        _page.SetInt(COSName.ROTATE, rotation);
    }

    /// <summary>
    /// Gets the key of this Page in the structural parent tree.
    /// </summary>
    /// <returns>
    /// The integer key of the page's entry in the structural parent tree, or -1 if there isn't any.
    /// </returns>
    public int GetStructParents()
    {
        return _page.GetInt(COSName.STRUCT_PARENTS);
    }

    /// <summary>
    /// Sets the key for this page in the structural parent tree.
    /// </summary>
    /// <param name="structParents">The new key for this page.</param>
    public void SetStructParents(int structParents)
    {
        _page.SetInt(COSName.STRUCT_PARENTS, structParents);
    }

    /// <summary>
    /// Returns <see langword="true"/> if this page has one or more content streams.
    /// </summary>
    /// <returns><see langword="true"/> if the page has a non-empty content stream, otherwise <see langword="false"/>.</returns>
    public bool HasContents()
    {
        COSBase? contents = _page.GetDictionaryObject(COSName.CONTENTS);
        if (contents is COSStream stream)
        {
            return stream.HasData();
        }
        else if (contents is COSArray array)
        {
            return !array.IsEmpty();
        }

        return false;
    }

    public IEnumerable<PDThreadBead> GetThreadBeads()
    {
        COSArray? beads = _page.GetCOSArray(COSName.B);
        if (beads == null)
        {
            beads = new COSArray();
        }

        List<PDThreadBead> pdObjects = new(beads.Size());
        for (int i = 0; i < beads.Size(); i++)
        {
            if (beads.GetObject(i) is COSDictionary dictionary)
            {
                pdObjects.Add(new PDThreadBead(dictionary));
            }
        }

        return new COSArrayList<PDThreadBead>(pdObjects, beads);
    }

    /// <summary>
    /// Sets the list of thread beads.
    /// </summary>
    /// <param name="beads">A list of <see cref="PDThreadBead"/> objects or null.</param>
    public void SetThreadBeads(IList<PDThreadBead>? beads)
    {
        if (beads == null)
        {
            _page.RemoveItem(COSName.B);
            return;
        }

        _page.SetItem(COSName.B, COSArrayList<object>.ConverterToCOSArray(beads.Cast<object>().ToList()));
    }

    /// <summary>
    /// Gets the page transition associated with this page, if any.
    /// </summary>
    public PDTransition? GetTransition()
    {
        COSDictionary? transition = _page.GetCOSDictionary(COSName.GetPDFName("Trans"));
        return transition != null ? new PDTransition(transition) : null;
    }

    /// <summary>
    /// Sets the page transition.
    /// </summary>
    /// <param name="transition">The transition to set, or null to clear.</param>
    public void SetTransition(PDTransition? transition)
    {
        _page.SetItem(COSName.GetPDFName("Trans"), transition);
    }

    /// <summary>
    /// Sets the page transition and display duration.
    /// </summary>
    /// <param name="transition">The transition to set.</param>
    /// <param name="duration">The maximum display duration in seconds.</param>
    public void SetTransition(PDTransition transition, float duration)
    {
        _page.SetItem(COSName.GetPDFName("Trans"), transition);
        _page.SetItem(COSName.GetPDFName("Dur"), new COSFloat(duration));
    }

    /// <summary>
    /// Returns the annotation list for this page.
    /// </summary>
    public IList<PDAnnotation> GetAnnotations()
    {
        COSArray? annots = _page.GetCOSArray(COSName.GetPDFName("Annots"));
        if (annots == null)
        {
            return new COSArrayList<PDAnnotation>(_page, COSName.GetPDFName("Annots"));
        }

        List<PDAnnotation> annotations = new(annots.Size());
        for (int i = 0; i < annots.Size(); i++)
        {
            COSBase? item = annots.GetObject(i);
            if (item is COSDictionary dictionary)
            {
                try
                {
                    annotations.Add(PDAnnotation.CreateAnnotation(dictionary));
                }
                catch (IOException ex)
                {
                    LOG.LogError(ex, "{ErrorMessage}", ex.Message);
                }
            }
        }
        return new COSArrayList<PDAnnotation>(annotations, annots);
    }

    public IList<PDAnnotation> GetAnnotations(AnnotationFilter annotationFilter)
    {
        ArgumentNullException.ThrowIfNull(annotationFilter);
        return GetAnnotations().Where(annotation => annotationFilter(annotation)).ToList();
    }

    /// <summary>
    /// Sets the annotation list for this page.
    /// </summary>
    public void SetAnnotations(IList<PDAnnotation>? annotations)
    {
        _page.SetItem(COSName.GetPDFName("Annots"), COSArrayList<object>.ConverterToCOSArray(annotations?.Cast<object>().ToList()));
    }

    /// <summary>
    /// Gets the page additional actions.
    /// </summary>
    public PDPageAdditionalActions GetActions()
    {
        COSDictionary? addAct = _page.GetCOSDictionary(COSName.AA);
        if (addAct == null)
        {
            addAct = new COSDictionary();
            _page.SetItem(COSName.AA, addAct);
        }
        return new PDPageAdditionalActions(addAct);
    }

    /// <summary>
    /// Sets the page additional actions.
    /// </summary>
    public void SetActions(PDPageAdditionalActions? actions)
    {
        _page.SetItem(COSName.AA, actions);
    }

    public COSBase? GetContents()
    {
        return _page.GetDictionaryObject(COSName.CONTENTS);
    }

    public IEnumerable<PDStream> GetContentStreams()
    {
        COSBase? contents = GetContents();
        if (contents is COSStream stream)
        {
            yield return new PDStream(stream);
        }
        else if (contents is COSArray array)
        {
            for (int i = 0; i < array.Size(); i++)
            {
                if (array.GetObject(i) is COSStream item)
                {
                    yield return new PDStream(item);
                }
            }
        }
    }

    public void SetContents(PDStream? contents)
    {
        _page.SetItem(COSName.CONTENTS, contents);
    }

    public void SetContents(IList<PDStream> contents)
    {
        ArgumentNullException.ThrowIfNull(contents);
        COSArray array = new();
        foreach (PDStream stream in contents)
        {
            array.Add(stream.GetCOSObject());
        }

        _page.SetItem(COSName.CONTENTS, array);
    }

    Stream? PDContentStream.GetContents()
    {
        COSBase? contents = GetContents();
        return GetContentsAsInputStream() ?? (contents switch
        {
            COSStream stream => stream.CreateInputStream(),
            COSArray array => CreateConcatenatedContentsStream(array),
            _ => null,
        });
    }

    RandomAccessRead? PDContentStream.GetContentsForRandomAccess()
    {
        if (GetContents() is COSStream stream)
        {
            return stream.CreateView();
        }

        if (GetContents() is COSArray array)
        {
            using Stream contents = CreateConcatenatedContentsStream(array);
            return new RandomAccessReadBuffer(contents);
        }

        return null;
    }

    public RandomAccessRead? GetContentsForRandomAccess()
    {
        return ((PDContentStream)this).GetContentsForRandomAccess();
    }

    public RandomAccessRead? GetContentsForStreamParsing()
    {
        Stream? input = GetContentsAsInputStream();
        return input is null ? GetContentsForRandomAccess() : new NonSeekableRandomAccessReadInputStream(input);
    }

    private Stream? GetContentsAsInputStream()
    {
        if (GetContents() is COSStream stream && IsDecodedWhileParsing(stream))
        {
            return OpenContentStream(stream);
        }

        if (GetContents() is COSArray array)
        {
            List<COSStream> streams = Enumerable.Range(0, array.Size())
                .Select(array.GetObject).OfType<COSStream>().ToList();
            if (streams.Count > 0 && streams.All(IsDecodedWhileParsing))
            {
                return new ContentStreamSequence(streams);
            }
        }
        return null;
    }

    private static bool IsDecodedWhileParsing(COSStream stream)
    {
        COSBase? filters = stream.GetFilters();
        if (filters is null)
        {
            return true;
        }
        return !stream.UsesNonDefaultStreamCache && COSName.FLATE_DECODE.Equals(filters) &&
            stream.GetCOSDictionary(COSName.DECODE_PARMS)?.GetInt(COSName.PREDICTOR, 1) is not > 1;
    }

    private static Stream OpenContentStream(COSStream stream)
    {
        Stream? raw = null;
        try
        {
            raw = stream.CreateRawInputStream();
            return stream.GetFilters() is null ? raw : new FlateFilterDecoderStream(raw);
        }
        catch (IOException exception)
        {
            raw?.Dispose();
            LOG.LogWarning(exception, "Skipped malformed content stream");
            return Stream.Null;
        }
    }

    // Open each decoded stream only after consuming the previous one and its delimiter.
    private sealed class ContentStreamSequence(IReadOnlyList<COSStream> streams) : Stream
    {
        private Stream? _current;
        private int _nextIndex;
        private bool _disposed;

        public override bool CanRead => !_disposed;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int ReadByte()
        {
            Span<byte> buffer = stackalloc byte[1];
            return Read(buffer) == 0 ? -1 : buffer[0];
        }

        public override int Read(Span<byte> buffer)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (buffer.IsEmpty)
            {
                return 0;
            }

            while (true)
            {
                if (_current is null)
                {
                    if (_nextIndex == streams.Count)
                    {
                        return 0;
                    }
                    _current = OpenContentStream(streams[_nextIndex++]);
                }

                int read = _current.Read(buffer);
                if (read > 0)
                {
                    return read;
                }

                _current.Dispose();
                _current = null;
                if (_nextIndex < streams.Count)
                {
                    buffer[0] = (byte)'\n';
                    return 1;
                }
            }
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _disposed = true;
                _current?.Dispose();
                _current = null;
            }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Returns the resource dictionary for this page, or <see langword="null"/> if none is set.
    /// Resources are inherited from parent nodes in the page tree when not set directly on the page.
    /// </summary>
    public PDResources? GetResources()
    {
        COSBase? resourceBase = PDPageTree.GetInheritableAttribute(_page, COSName.RESOURCES);
        if (resourceBase is COSDictionary resourceDict)
        {
            return new PDResources(resourceDict, _resourceCache);
        }

        return null;
    }

    PDRectangle? PDContentStream.GetBBox() => GetCropBox();

    Matrix PDContentStream.GetMatrix() => new();

    public PDRectangle? GetBBox()
    {
        return GetCropBox();
    }

    public Matrix GetMatrix()
    {
        return new Matrix();
    }

    public PDMetadata? GetMetadata()
    {
        COSStream? metadata = _page.GetCOSStream(COSName.METADATA);
        return metadata is null ? null : new PDMetadata(metadata);
    }

    public void SetMetadata(PDMetadata? metadata)
    {
        _page.SetItem(COSName.METADATA, metadata);
    }

    public ResourceCache? GetResourceCache()
    {
        return _resourceCache;
    }

    /// <summary>
    /// Sets the resource dictionary for this page.
    /// </summary>
    /// <param name="resources">The resource dictionary, or <see langword="null"/> to remove it.</param>
    public void SetResources(PDResources? resources)
    {
        if (resources is null)
        {
            _page.RemoveItem(COSName.RESOURCES);
        }
        else
        {
            _page.SetItem(COSName.RESOURCES, resources.GetCOSObject());
        }
    }

    public void RemovePageResourceFromCache()
    {
        if (_resourceCache is null)
        {
            return;
        }

        // Limit purge operation to page resources; don't remove inherited resources.
        RemoveResources(_page.GetCOSDictionary(COSName.RESOURCES));
    }

    private void RemoveResources(COSDictionary? resources)
    {
        if (resources is null || _resourceCache is null)
        {
            return;
        }

        foreach (COSObject indirect in GetIndirectResourceObjects(resources, COSName.COLORSPACE))
        {
            _resourceCache.RemoveColorSpace(indirect);
        }
        foreach (COSObject indirect in GetIndirectResourceObjects(resources, COSName.GetPDFName("ExtGState")))
        {
            _resourceCache.RemoveExtState(indirect);
        }
        foreach (COSObject indirect in GetIndirectResourceObjects(resources, COSName.GetPDFName("Pattern")))
        {
            _resourceCache.RemovePattern(indirect);
        }
        foreach (COSObject indirect in GetIndirectResourceObjects(resources, COSName.GetPDFName("Properties")))
        {
            _resourceCache.RemoveProperties(indirect);
        }
        foreach (COSObject indirect in GetIndirectResourceObjects(resources, COSName.SHADING))
        {
            _resourceCache.RemoveShading(indirect);
        }
        foreach (COSObject indirect in GetIndirectResourceObjects(resources, COSName.GetPDFName("Font")))
        {
            PDFont? removedFont = _resourceCache.RemoveFont(indirect);
            if (removedFont is null)
            {
                continue;
            }

            COSDictionary fontDictionary = removedFont.GetCOSObject();
            if (removedFont is PDType0Font)
            {
                COSArray? descendantFonts = fontDictionary.GetCOSArray(COSName.GetPDFName("DescendantFonts"));
                if (descendantFonts is not null && descendantFonts.Size() > 0)
                {
                    COSBase? descendantFontBaseObject = descendantFonts.Get(0);
                    if (descendantFontBaseObject is COSObject descendantIndirect)
                    {
                        _resourceCache.RemoveCIDFont(descendantIndirect);
                    }

                    // The font descriptor of a Type 0 font is part of the descendant font,
                    // not of the parent font.
                    if (descendantFonts.GetObject(0) is COSDictionary descendantFont)
                    {
                        COSObject? fdIndirectObject = descendantFont.GetCOSObject(
                            COSName.GetPDFName("FontDescriptor"));
                        if (fdIndirectObject is not null)
                        {
                            _resourceCache.RemoveFontDescriptor(fdIndirectObject);
                        }
                    }
                }
            }
            else
            {
                COSObject? fdIndirectObject = fontDictionary.GetCOSObject(
                    COSName.GetPDFName("FontDescriptor"));
                if (fdIndirectObject is not null)
                {
                    _resourceCache.RemoveFontDescriptor(fdIndirectObject);
                }
            }
        }
        foreach (COSObject indirect in GetIndirectResourceObjects(resources, COSName.GetPDFName("XObject")))
        {
            PDXObject? removedXObject = _resourceCache.RemoveXObject(indirect);
            if (removedXObject is PDFormXObject formXObject)
            {
                RemoveResources(formXObject.GetCOSObject()?.GetCOSDictionary(COSName.RESOURCES));
            }
        }
    }

    private static List<COSObject> GetIndirectResourceObjects(
        COSDictionary pageResources,
        COSName kind)
    {
        COSDictionary? resourcesDictionary = pageResources.GetCOSDictionary(kind);
        if (resourcesDictionary is null)
        {
            return [];
        }

        return resourcesDictionary.GetValues()
            .OfType<COSObject>()
            .Where(indirect => indirect.IsDereferenced())
            .ToList();
    }

    public List<PDViewportDictionary>? GetViewports()
    {
        COSArray? viewports = _page.GetCOSArray(COSName.VP);
        if (viewports is null)
        {
            return null;
        }

        List<PDViewportDictionary> result = new(viewports.Size());
        for (int i = 0; i < viewports.Size(); i++)
        {
            if (viewports.GetObject(i) is COSDictionary dictionary)
            {
                result.Add(new PDViewportDictionary(dictionary));
            }
            else
            {
                LOG.LogWarning("Array element {Viewport} is skipped, must be a (viewport) dictionary",
                    viewports.GetObject(i));
            }
        }

        return result;
    }

    public void SetViewports(IList<PDViewportDictionary>? viewports)
    {
        _page.SetItem(COSName.VP, viewports is null ? null : new COSArray(viewports));
    }

    public float GetUserUnit()
    {
        float userUnit = _page.GetFloat(COSName.USER_UNIT, 1f);
        return userUnit > 0 ? userUnit : 1f;
    }

    public void SetUserUnit(float userUnit)
    {
        if (userUnit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(userUnit), "UserUnit must be greater than zero.");
        }

        _page.SetFloat(COSName.USER_UNIT, userUnit);
    }

    /// <summary>
    /// Clips the given box to the bounds of the media box.
    /// </summary>
    private PDRectangle ClipToMediaBox(PDRectangle box)
    {
        PDRectangle mediaBox = GetMediaBox();
        PDRectangle result = new();
        result.SetLowerLeftX(Math.Max(mediaBox.GetLowerLeftX(), box.GetLowerLeftX()));
        result.SetLowerLeftY(Math.Max(mediaBox.GetLowerLeftY(), box.GetLowerLeftY()));
        result.SetUpperRightX(Math.Min(mediaBox.GetUpperRightX(), box.GetUpperRightX()));
        result.SetUpperRightY(Math.Min(mediaBox.GetUpperRightY(), box.GetUpperRightY()));
        return result;
    }

    private static Stream CreateConcatenatedContentsStream(COSArray array)
    {
        MemoryStream output = new();
        for (int i = 0; i < array.Size(); i++)
        {
            if (array.GetObject(i) is not COSStream stream)
            {
                continue;
            }

            using Stream input = stream.CreateInputStream();
            input.CopyTo(output);
            // The upstream seekable/fallback path includes a delimiter after each stream.
            output.WriteByte((byte)'\n');
        }

        output.Position = 0;
        return output;
    }
}
