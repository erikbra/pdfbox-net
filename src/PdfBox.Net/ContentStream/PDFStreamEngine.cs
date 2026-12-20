/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/contentstream/PDFStreamEngine.java
 * PDFBOX_SOURCE_COMMIT: aba442860ed4f9f99f9e52e78e34bb23570c2390
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: 24b448444e81eeba0b583ed85eda0a27c80065df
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

using PdfBox.Net.ContentStream.Operator;
using PdfBox.Net.ContentStream.Operator.Color;
using PdfBox.Net.ContentStream.Operator.Graphics;
using PdfBox.Net.ContentStream.Operator.MarkedContent;
using PdfBox.Net.ContentStream.Operator.State;
using PdfBox.Net.ContentStream.Operator.Text;
using PdfBox.Net.COS;
using PdfBox.Net.Filter;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Common;
using PdfBox.Net.PDModel.Interactive.Annotation;
using PdfBox.Net.PDModel.Graphics.Color;
using PdfBox.Net.PDModel.Font;
using PdfBox.Net.PDModel.Graphics;
using PdfBox.Net.PDModel.Graphics.Form;
using PdfBox.Net.PDModel.Graphics.Patterns;
using PdfBox.Net.PDModel.Graphics.State;
using PdfBox.Net.PDModel.Resources;
using PdfBox.Net.PdfParser;
using PdfBox.Net.Rendering;
using PdfBox.Net.Util;
using Microsoft.Extensions.Logging;
using PdfBox.Net.Logging;
using ContentOperator = PdfBox.Net.ContentStream.Operator.Operator;

namespace PdfBox.Net.ContentStream;

/// <summary>
/// Execution core for PDF content streams.
/// Manages an operator registry, a graphics-state stack, and text matrices,
/// and drives token-by-token dispatch of parsed content stream operators.
/// </summary>
public class PDFStreamEngine
{
    private static ILogger<PDFStreamEngine> LOG => PdfBoxLogging.CreateLogger<PDFStreamEngine>();

    private static readonly PDFont DefaultFont = new PDType1Font(PDType1Font.FontName.HELVETICA);

    protected internal enum PathSegmentType
    {
        MoveTo,
        LineTo,
        CurveTo,
        Close
    }

    protected internal readonly record struct PathSegment(
        PathSegmentType Type,
        float X1,
        float Y1,
        float X2,
        float Y2,
        float X3,
        float Y3);

    // Nested streams can multiply work even when their recursion depth is limited.
    private const long MinNestedOperators = 10_000_000;
    private const long NestedOperatorsPerOperator = 100;

    private int _streamDepth;
    private long _operatorCount;
    private long _nestedOperatorCount;
    private bool _nestedOperatorLimitReached;

    private readonly Dictionary<string, OperatorProcessor> _operatorsByName = new();
    private readonly Stack<PDGraphicsState> _graphicsStateStack = new();
    private readonly List<PathSegment> _currentPath = [];
    private PDGraphicsState _currentGraphicsState = new();
    private Matrix _textMatrix = new();
    private Matrix _textLineMatrix = new();
    private Matrix _initialMatrix = new();
    // The .NET matrix API is non-nullable; track Java's null text-matrix state separately.
    // A stand-alone operator engine starts with its existing identity-matrix state.
    internal bool IsTextObjectActive { get; private set; } = true;
    internal void SetTextObjectActive(bool active) => IsTextObjectActive = active;
    private (float X, float Y)? _currentPoint;
    private int? _pendingClipWindingRule;
    private int _compatibilitySectionDepth;
    private PDPage? _currentPage;
    private PDResources? _resources;

    private readonly record struct GraphicsStackSnapshot(PDGraphicsState Current, List<PDGraphicsState> SavedStatesTopFirst);

    public PDFStreamEngine()
    {
        RegisterOperators();
    }

    // ── Operator registry ─────────────────────────────────────────────────────

    /// <summary>
    /// Registers an operator processor; a later registration for the same operator
    /// name replaces the earlier one.
    /// </summary>
    public void AddOperator(OperatorProcessor op)
    {
        if (op != null)
        {
            _operatorsByName[op.Name] = op;
        }
    }

    // ── Page / stream processing ──────────────────────────────────────────────

    /// <summary>
    /// Processes all content streams of the given page.
    /// </summary>
    public virtual void ProcessPage(PDPage page)
    {
        _currentPage = page;
        _operatorCount = 0;
        _nestedOperatorCount = 0;
        _nestedOperatorLimitReached = false;
        IsTextObjectActive = false;
        _currentGraphicsState = new PDGraphicsState(page.GetCropBox());
        _graphicsStateStack.Clear();
        _textMatrix = new Matrix();
        _textLineMatrix = new Matrix();
        _initialMatrix = new Matrix();
        _currentPath.Clear();
        _currentPoint = null;
        _pendingClipWindingRule = null;
        _compatibilitySectionDepth = 0;
        _shouldProcessColorOperators = true;
        _resources = page.GetResources();

        if (page.HasContents())
        {
            COSBase? contents = page.GetContents();
            if (contents is COSStream stream)
            {
                using Stream content = stream.CreateInputStream();
                ProcessStream(content);
            }
            else if (contents is COSArray array)
            {
                using MemoryStream combinedStream = new();
                for (int i = 0; i < array.Size(); i++)
                {
                    if (array.GetObject(i) is COSStream s)
                    {
                        using Stream contentPart = s.CreateInputStream();
                        contentPart.CopyTo(combinedStream);
                    }
                }

                combinedStream.Position = 0;
                ProcessStream(combinedStream);
            }
        }
    }

    /// <summary>
    /// Parses and executes all operators in the given raw content stream.
    /// </summary>
    protected void ProcessStream(Stream contentStream)
    {
        if (_streamDepth > 0 && _nestedOperatorLimitReached)
        {
            return;
        }

        _streamDepth++;
        try
        {
            IList<object> tokens = PDFStreamParser.Parse(contentStream);
            var operands = new List<COSBase>();
            foreach (object token in tokens)
            {
                if (token is ContentOperator op)
                {
                    if (!CountOperator())
                    {
                        return;
                    }

                    // Pass a snapshot so processors and callers can safely retain references.
                    ProcessOperator(op, new List<COSBase>(operands));
                    operands.Clear();
                }
                else if (token is COSBase cosBase)
                {
                    operands.Add(cosBase);
                }
            }
        }
        finally
        {
            _streamDepth--;
        }
    }

    private bool CountOperator()
    {
        if (_streamDepth <= 1)
        {
            _operatorCount++;
            return true;
        }

        if (_nestedOperatorLimitReached)
        {
            return false;
        }

        if (++_nestedOperatorCount <= Math.Max(MinNestedOperators, NestedOperatorsPerOperator * _operatorCount))
        {
            return true;
        }

        _nestedOperatorLimitReached = true;
        LOG.LogError("Too many operators in nested streams on this page, skipping the remaining nested streams ({OperatorCount} operators, {NestedOperatorCount} operators in nested streams)",
            _operatorCount, _nestedOperatorCount - 1);
        return false;
    }

    private bool _shouldProcessColorOperators = true;

    public bool IsShouldProcessColorOperators() => _shouldProcessColorOperators;

    protected void ProcessTilingPattern(PDTilingPattern tilingPattern, PDColor? color, PDColorSpace? colorSpace, Matrix patternMatrix)
    {
        ArgumentNullException.ThrowIfNull(tilingPattern);
        ArgumentNullException.ThrowIfNull(patternMatrix);

        PDResources? previousResources = _resources;
        _resources = tilingPattern.GetResources() ?? previousResources;
        Matrix previousInitialMatrix = _initialMatrix;
        _initialMatrix = Matrix.Concatenate(_initialMatrix, patternMatrix);

        GraphicsStackSnapshot savedStack = SaveGraphicsStack();
        List<PathSegment> savedPath = [.. _currentPath];
        (float X, float Y)? savedCurrentPoint = _currentPoint;
        int? savedPendingClipWindingRule = _pendingClipWindingRule;
        _currentPath.Clear();
        _currentPoint = null;
        _pendingClipWindingRule = null;

        bool previousShouldProcessColor = _shouldProcessColorOperators;
        _shouldProcessColorOperators = tilingPattern.GetPaintType() != PDTilingPattern.PAINT_UNCOLORED;
        try
        {
            // A pattern is a separate content stream with a clean graphics state.
            // Inheriting the painted object's CTM, clipping path, or soft mask moves
            // its cell outside the tile raster (notably for pattern-filled stencils).
            _currentGraphicsState = new PDGraphicsState();
            if (colorSpace is not null && color is not null)
            {
                PDColor patternColor = new(color.GetComponents(), colorSpace);
                _currentGraphicsState.SetNonStrokingColorSpace(colorSpace);
                _currentGraphicsState.SetNonStrokingColor(patternColor);
                _currentGraphicsState.SetStrokingColorSpace(colorSpace);
                _currentGraphicsState.SetStrokingColor(patternColor);
            }

            ConcatenateMatrix(patternMatrix);
            ClipToRect(tilingPattern.GetBBox());
            using Stream content = tilingPattern.GetContents();
            ProcessStream(content);
        }
        finally
        {
            _shouldProcessColorOperators = previousShouldProcessColor;
            _resources = previousResources;
            _initialMatrix = previousInitialMatrix;
            RestoreGraphicsStack(savedStack);
            _currentPath.Clear();
            _currentPath.AddRange(savedPath);
            _currentPoint = savedCurrentPoint;
            _pendingClipWindingRule = savedPendingClipWindingRule;
        }
    }

    /// <summary>
    /// Dispatches a single operator to the registered processor (if any).
    /// </summary>
    protected virtual void ProcessOperator(ContentOperator op, IList<COSBase> operands)
    {
        if (_operatorsByName.TryGetValue(op.GetName(), out OperatorProcessor? processor))
        {
            try
            {
                processor.Process(op, operands);
            }
            catch (IOException exception)
            {
                OperatorException(op, operands, exception);
            }
        }
    }

    protected virtual void OperatorException(ContentOperator op, IList<COSBase> operands,
        IOException exception)
    {
        if (exception is MissingOperandException or MissingResourceException or MissingImageReaderException)
        {
            LOG.LogError(exception, "{Message}", exception.Message);
        }
        else if (exception is EmptyGraphicsStackException)
        {
            LOG.LogWarning(exception, "{Message}", exception.Message);
        }
        else if (op.GetName() == "Do")
        {
            LOG.LogWarning(exception, "{Message}", exception.Message);
        }
        else if (exception.InnerException is InvalidDataException)
        {
            LOG.LogWarning(exception, "{Message}", exception.Message);
        }
        else
        {
            throw exception;
        }
    }

    // ── Graphics-state stack ──────────────────────────────────────────────────

    /// <summary>Pushes a copy of the current graphics state (PDF "q" operator).</summary>
    internal void SaveGraphicsState()
    {
        _graphicsStateStack.Push(_currentGraphicsState);
        _currentGraphicsState = _currentGraphicsState.Clone();
    }

    /// <summary>Pops the most recently saved graphics state (PDF "Q" operator).</summary>
    internal void RestoreGraphicsState()
    {
        if (_graphicsStateStack.Count > 0)
        {
            _currentGraphicsState = _graphicsStateStack.Pop();
        }
    }

    private GraphicsStackSnapshot SaveGraphicsStack()
    {
        GraphicsStackSnapshot snapshot = new(_currentGraphicsState, _graphicsStateStack.ToList());
        _graphicsStateStack.Clear();
        _currentGraphicsState = _currentGraphicsState.Clone();
        return snapshot;
    }

    private void RestoreGraphicsStack(GraphicsStackSnapshot snapshot)
    {
        _currentGraphicsState = snapshot.Current;
        _graphicsStateStack.Clear();
        for (int i = snapshot.SavedStatesTopFirst.Count - 1; i >= 0; i--)
        {
            _graphicsStateStack.Push(snapshot.SavedStatesTopFirst[i]);
        }
    }

    /// <summary>
    /// Returns the depth of the graphics-state save stack (number of pending "q" saves).
    /// </summary>
    protected internal int GraphicsStateStackDepth => _graphicsStateStack.Count;

    /// <summary>
    /// Concatenates <paramref name="m"/> with the current transformation matrix:
    /// CTM' = m × CTM (PDF "cm" operator semantics).
    /// </summary>
    internal void ConcatenateMatrix(Matrix m)
    {
        _currentGraphicsState.SetCurrentTransformationMatrix(
            m.Multiply(_currentGraphicsState.GetCurrentTransformationMatrix()));
    }

    internal void SetLineWidth(float width) => _currentGraphicsState.SetLineWidth(width);
    internal void SetLineCap(int lineCap) => _currentGraphicsState.SetLineCap(lineCap);
    internal void SetLineJoin(int lineJoin) => _currentGraphicsState.SetLineJoin(lineJoin);
    internal void SetMiterLimit(float miterLimit) => _currentGraphicsState.SetMiterLimit(miterLimit);
    internal void SetLineDashPattern(float[] dashArray, int phase) => _currentGraphicsState.SetLineDashPattern(new PDLineDashPattern(dashArray, phase));
    internal void SetFlatness(float flatness) => _currentGraphicsState.SetFlatness(flatness);
    internal void SetRenderingIntent(string renderingIntent) => _currentGraphicsState.SetRenderingIntent(renderingIntent);
    internal void SetStrokingColorSpace(PDColorSpace colorSpace) => _currentGraphicsState.SetStrokingColorSpace(colorSpace);
    internal void SetNonStrokingColorSpace(PDColorSpace colorSpace) => _currentGraphicsState.SetNonStrokingColorSpace(colorSpace);
    internal void SetStrokingColor(PDColor color) => _currentGraphicsState.SetStrokingColor(color);
    internal void SetNonStrokingColor(PDColor color) => _currentGraphicsState.SetNonStrokingColor(color);

    // ── Path and clipping state ────────────────────────────────────────────────

    public virtual void MoveTo(float x, float y)
    {
        _currentPath.Add(new PathSegment(PathSegmentType.MoveTo, x, y, 0, 0, 0, 0));
        _currentPoint = (x, y);
    }

    public virtual void LineTo(float x, float y)
    {
        _currentPath.Add(new PathSegment(PathSegmentType.LineTo, x, y, 0, 0, 0, 0));
        _currentPoint = (x, y);
    }

    public virtual void CurveTo(float x1, float y1, float x2, float y2, float x3, float y3)
    {
        _currentPath.Add(new PathSegment(PathSegmentType.CurveTo, x1, y1, x2, y2, x3, y3));
        _currentPoint = (x3, y3);
    }

    public virtual void ClosePath()
    {
        _currentPath.Add(new PathSegment(PathSegmentType.Close, 0, 0, 0, 0, 0, 0));
    }

    public virtual void AppendRectangle(float x, float y, float width, float height)
    {
        MoveTo(x, y);
        LineTo(x + width, y);
        LineTo(x + width, y + height);
        LineTo(x, y + height);
        ClosePath();
    }

    public virtual Point2D? GetCurrentPoint()
    {
        return _currentPoint.HasValue ? new Point2D(_currentPoint.Value.X, _currentPoint.Value.Y) : null;
    }
    protected internal IReadOnlyList<PathSegment> GetCurrentPathSegments() => _currentPath;

    private void ApplyPendingClip()
    {
        if (_pendingClipWindingRule.HasValue)
        {
            ApplyClip(_pendingClipWindingRule.Value);
            _pendingClipWindingRule = null;
        }
    }

    public virtual void Clip(int windingRule)
    {
        _pendingClipWindingRule = windingRule;
        ApplyPendingClip();
    }

    private void ApplyClip(int windingRule)
    {
        _currentGraphicsState.SetClippingWindingRule(windingRule);
        if (_currentPath.Count > 0)
        {
            _currentGraphicsState.IntersectClippingPath(
                GetCurrentPathSegments(),
                _currentGraphicsState.GetCurrentTransformationMatrix(),
                windingRule);
        }
    }

    public virtual void StrokePath()
    {
        ApplyPendingClip();
        OnStrokePath(GetCurrentPathSegments(), GetGraphicsState());
        _currentPath.Clear();
        _currentPoint = null;
    }

    public virtual void FillPath(int windingRule)
    {
        ApplyPendingClip();
        OnFillPath(windingRule, GetCurrentPathSegments(), GetGraphicsState());
        _currentPath.Clear();
        _currentPoint = null;
    }

    public virtual void FillAndStrokePath(int windingRule)
    {
        ApplyPendingClip();
        OnFillAndStrokePath(windingRule, GetCurrentPathSegments(), GetGraphicsState());
        _currentPath.Clear();
        _currentPoint = null;
    }

    /// <summary>Called when the current path should be stroked. Override to provide rendering.</summary>
    protected virtual void OnStrokePath(IReadOnlyList<PathSegment> path, PDGraphicsState graphicsState)
    {
    }

    /// <summary>Called when the current path should be filled. Override to provide rendering.</summary>
    protected virtual void OnFillPath(int windingRule, IReadOnlyList<PathSegment> path, PDGraphicsState graphicsState)
    {
    }

    /// <summary>Called when the current path should be filled then stroked. Override to provide rendering.</summary>
    protected virtual void OnFillAndStrokePath(int windingRule, IReadOnlyList<PathSegment> path, PDGraphicsState graphicsState)
    {
    }

    public virtual void EndPath()
    {
        ApplyPendingClip();
        _currentPath.Clear();
        _currentPoint = null;
    }

    // ── Text-matrix management ────────────────────────────────────────────────

    /// <summary>Sets both text matrix and text line matrix simultaneously.</summary>
    internal void SetTextMatrices(Matrix textMatrix, Matrix textLineMatrix)
    {
        _textMatrix = textMatrix ?? new Matrix();
        _textLineMatrix = textLineMatrix ?? new Matrix();
    }

    /// <summary>Returns the current text line matrix.</summary>
    protected internal Matrix GetTextLineMatrix() => _textLineMatrix;

    protected internal bool IsInCompatibilitySection() => _compatibilitySectionDepth > 0;

    /// <summary>Sets the text line matrix.</summary>
    internal void SetTextLineMatrix(Matrix textLineMatrix)
    {
        _textLineMatrix = textLineMatrix ?? new Matrix();
    }

    // ── Glyph rendering ───────────────────────────────────────────────────────

    /// <summary>
    /// Processes encoded text bytes by letting the current font read each character code,
    /// computing the text rendering matrix and calling <see cref="ShowGlyph"/> for each.
    /// </summary>
    internal void ShowStringGlyphs(byte[] bytes)
    {
        if (!IsTextObjectActive || bytes is null || bytes.Length == 0) return;

        PDTextState textState = _currentGraphicsState.GetTextState();
        float fontSize = textState.GetFontSize();
        float horizontalScaling = textState.GetHorizontalScaling() / 100f;
        float charSpacing = textState.GetCharacterSpacing();
        float rise = textState.GetRise();
        PDFont? currentFont = textState.GetFont();
        if (currentFont is null)
        {
            LOG.LogWarning("No current font, will use default");
        }
        PDFont font = currentFont ?? DefaultFont;
        Matrix parameters = new Matrix(fontSize * horizontalScaling, 0, 0, fontSize, 0, rise);

        using MemoryStream input = new(bytes, writable: false);
        while (input.Position < input.Length)
        {
            long before = input.Position;
            int code = font.ReadCode(input);
            int codeLength = (int)(input.Position - before);
            if (code < 0 || codeLength <= 0)
            {
                break;
            }

            float wordSpacing = 0;
            if (codeLength == 1 && code == 32)
            {
                wordSpacing = textState.GetWordSpacing();
            }

            Matrix ctm = _currentGraphicsState.GetCurrentTransformationMatrix();
            Matrix textRenderingMatrix = parameters.Multiply(_textMatrix).Multiply(ctm);
            if (font.IsVertical())
            {
                textRenderingMatrix = textRenderingMatrix.Translate(font.GetPositionVector(code));
            }

            Vector displacement = font.GetDisplacement(code);

            ShowGlyph(textRenderingMatrix, font, code, displacement);

            float tx;
            float ty;
            if (font.IsVertical())
            {
                tx = 0;
                ty = displacement.GetY() * fontSize + charSpacing + wordSpacing;
            }
            else
            {
                tx = (displacement.GetX() * fontSize + charSpacing + wordSpacing) * horizontalScaling;
                ty = 0;
            }

            _textMatrix = _textMatrix.Translate(tx, ty);
        }
    }

    internal void LogInvalidTextAdjustmentObject(COSBase? obj)
    {
        if (obj is COSArray)
        {
            LOG.LogError("Nested arrays are not allowed in an array for TJ operation: {Object}",
                obj);
        }
        else if (obj is null)
        {
            LOG.LogError("(null) element in array for TJ operation");
        }
        else
        {
            LOG.LogError("Unknown type {TypeName} in array for TJ operation: {Object}",
                obj?.GetType().Name ?? "null", obj);
        }
    }

    // ── Protected / internal accessors used by subclasses and operators ───────

    /// <summary>Returns the current graphics state.</summary>
    protected internal PDGraphicsState GetGraphicsState() => _currentGraphicsState;

    /// <summary>Returns the current stream's initial matrix.</summary>
    public virtual Matrix GetInitialMatrix() => _initialMatrix;

    /// <summary>Returns the current text matrix.</summary>
    protected internal Matrix GetTextMatrix() => _textMatrix;

    /// <summary>Sets the current text matrix.</summary>
    protected internal void SetTextMatrix(Matrix textMatrix)
    {
        _textMatrix = textMatrix ?? new Matrix();
    }

    /// <summary>Returns the current page being processed.</summary>
    protected internal PDPage? GetCurrentPage() => _currentPage;

    /// <summary>Returns the currently active resource dictionary.</summary>
    protected internal PDResources? GetResources() => _resources;

    // ── Virtual hooks for subclasses ──────────────────────────────────────────

    public virtual void BeginMarkedContentSequence(COSName tag, COSDictionary? properties)
    {
    }

    public virtual void EndMarkedContentSequence()
    {
    }

    public virtual void MarkedContentPoint(COSName tag, COSDictionary? properties)
    {
    }

    public virtual void XObject(PDXObject xobject)
    {
        if (xobject is PDTransparencyGroup group)
        {
            ShowTransparencyGroup(group);
        }
        else if (xobject is PDFormXObject form)
        {
            ShowForm(form);
        }
    }

    /// <summary>Processes a form XObject.</summary>
    public virtual void ShowForm(PDFormXObject form)
    {
        ProcessChildStream(form.GetCOSObject(), form.GetResources(), form.GetMatrix(), form.GetBBox());
    }

    /// <summary>Processes a transparency group XObject.</summary>
    public virtual void ShowTransparencyGroup(PDTransparencyGroup form)
    {
        ShowForm(form);
    }

    /// <summary>Processes an annotation appearance stream.</summary>
    protected virtual void ProcessAnnotation(PDAnnotation annotation, PDAppearanceStream appearance)
    {
        ProcessChildStream(appearance.GetCOSObject(), appearance.GetResources(), appearance.GetMatrix(), appearance.GetBBox());
    }

    /// <summary>Processes a Type 3 glyph stream.</summary>
    protected virtual void ProcessType3Stream(PDType3CharProc charProc, Matrix textRenderingMatrix)
    {
        bool previousShouldProcessColor = _shouldProcessColorOperators;
        try
        {
            ProcessChildStream(charProc.GetCOSObject(), charProc.GetResources(),
                charProc.GetFont().GetFontMatrix().Multiply(textRenderingMatrix), charProc.GetGlyphBBox());
        }
        finally
        {
            _shouldProcessColorOperators = previousShouldProcessColor;
        }
    }

    private void ProcessChildStream(COSStream? stream, PDResources? resources, Matrix matrix, PDRectangle? bbox)
    {
        if (stream is null)
        {
            return;
        }
        GraphicsStackSnapshot savedStack = SaveGraphicsStack();
        PDResources? previousResources = _resources;
        Matrix previousInitialMatrix = _initialMatrix;
        Matrix previousTextMatrix = _textMatrix;
        Matrix previousTextLineMatrix = _textLineMatrix;
        bool previousTextObjectActive = IsTextObjectActive;
        _resources = resources ?? previousResources;
        try
        {
            ConcatenateMatrix(matrix);
            _initialMatrix = GetGraphicsState().GetCurrentTransformationMatrix();
            ClipToRect(bbox);
            using Stream content = stream.CreateInputStream();
            ProcessStream(content);
        }
        finally
        {
            _resources = previousResources;
            _initialMatrix = previousInitialMatrix;
            _textMatrix = previousTextMatrix;
            _textLineMatrix = previousTextLineMatrix;
            IsTextObjectActive = previousTextObjectActive;
            RestoreGraphicsStack(savedStack);
        }
    }

    private void ClipToRect(PDRectangle? bbox)
    {
        if (bbox is null || bbox.GetWidth() <= 0 || bbox.GetHeight() <= 0)
        {
            return;
        }

        PathSegment[] rectanglePath =
        [
            new(PathSegmentType.MoveTo, bbox.GetLowerLeftX(), bbox.GetLowerLeftY(), 0, 0, 0, 0),
            new(PathSegmentType.LineTo, bbox.GetUpperRightX(), bbox.GetLowerLeftY(), 0, 0, 0, 0),
            new(PathSegmentType.LineTo, bbox.GetUpperRightX(), bbox.GetUpperRightY(), 0, 0, 0, 0),
            new(PathSegmentType.LineTo, bbox.GetLowerLeftX(), bbox.GetUpperRightY(), 0, 0, 0, 0),
            new(PathSegmentType.Close, 0, 0, 0, 0, 0, 0),
        ];
        _currentGraphicsState.IntersectClippingPath(
            rectanglePath,
            _currentGraphicsState.GetCurrentTransformationMatrix(),
            1);
    }

    public virtual void BeginInlineImage()
    {
    }

    public virtual void BeginInlineImageData()
    {
    }

    public virtual void EndInlineImage()
    {
    }

    public virtual void ShadingFill(COSName shadingName)
    {
    }

    public virtual void BeginText()
    {
    }

    public virtual void EndText()
    {
    }

    public virtual void SetType3GlyphWidth(float wx, float wy)
    {
    }

    public virtual void SetType3GlyphWidthAndBoundingBox(float wx, float wy, float llx, float lly, float urx, float ury)
    {
        _shouldProcessColorOperators = false;
    }

    public virtual void BeginCompatibilitySection()
    {
        _compatibilitySectionDepth++;
    }

    public virtual void EndCompatibilitySection()
    {
        if (_compatibilitySectionDepth > 0)
        {
            _compatibilitySectionDepth--;
        }
    }

    protected virtual void ShowGlyph(Matrix textRenderingMatrix, PDFont font, int code, Vector displacement)
    {
    }

    private void RegisterOperators()
    {
        // Existing operator families.
        AddOperator(new PdfBox.Net.ContentStream.Operator.DrawObject(this));
        AddOperator(new BeginMarkedContentSequence(this));
        AddOperator(new BeginMarkedContentSequenceWithProperties(this));
        AddOperator(new EndMarkedContentSequence(this));
        AddOperator(new MarkedContentPoint(this));
        AddOperator(new MarkedContentPointWithProperties(this));
        AddOperator(new Concatenate(this));
        AddOperator(new Restore(this));
        AddOperator(new Save(this));
        AddOperator(new SetGraphicsStateParameters(this));
        AddOperator(new SetMatrix(this));
        AddOperator(new BeginText(this));
        AddOperator(new EndText(this));
        AddOperator(new MoveText(this));
        AddOperator(new MoveTextSetLeading(this));
        AddOperator(new NextLine(this));
        AddOperator(new SetCharSpacing(this));
        AddOperator(new SetFontAndSize(this));
        AddOperator(new SetTextHorizontalScaling(this));
        AddOperator(new SetTextLeading(this));
        AddOperator(new SetTextRenderingMode(this));
        AddOperator(new SetTextRise(this));
        AddOperator(new SetWordSpacing(this));
        AddOperator(new ShowText(this));
        AddOperator(new ShowTextAdjusted(this));
        AddOperator(new ShowTextLine(this));
        AddOperator(new ShowTextLineAndSpace(this));

        // State operators.
        AddOperator(new SetLineWidth(this));
        AddOperator(new SetLineCap(this));
        AddOperator(new SetLineJoin(this));
        AddOperator(new SetMiterLimit(this));
        AddOperator(new SetLineDashPattern(this));
        AddOperator(new SetFlatness(this));
        AddOperator(new SetRenderingIntent(this));

        // Path construction and painting.
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.MoveTo(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.LineTo(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.CurveTo(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.CurveToReplicateFinalPoint(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.CurveToReplicateInitialPoint(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.AppendRectangleToPath(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.ClosePath(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.StrokePath(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.CloseAndStrokePath(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.CloseAndFillNonZeroAndStrokePath(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.CloseAndFillEvenOddAndStrokePath(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.FillNonZeroRule(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.FillNonZeroRule(this, OperatorName.LEGACY_FILL_NON_ZERO));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.FillEvenOddRule(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.FillNonZeroAndStrokePath(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.FillEvenOddAndStrokePath(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.ClipNonZeroRule(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.ClipEvenOddRule(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.EndPath(this));

        // Color operators.
        AddOperator(new SetNonStrokingColor(this));
        AddOperator(new SetNonStrokingColorN(this));
        AddOperator(new SetNonStrokingColorSpace(this));
        AddOperator(new SetNonStrokingDeviceCMYKColor(this));
        AddOperator(new SetNonStrokingDeviceGrayColor(this));
        AddOperator(new SetNonStrokingDeviceRGBColor(this));
        AddOperator(new SetStrokingColor(this));
        AddOperator(new SetStrokingColorN(this));
        AddOperator(new SetStrokingColorSpace(this));
        AddOperator(new SetStrokingDeviceCMYKColor(this));
        AddOperator(new SetStrokingDeviceGrayColor(this));
        AddOperator(new SetStrokingDeviceRGBColor(this));

        // Inline images, shading, type3 and compatibility.
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.BeginInlineImage(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.BeginInlineImageData(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.EndInlineImage(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.ShadingFill(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.SetType3GlyphWidth(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.SetType3GlyphWidthAndBoundingBox(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.BeginCompatibilitySection(this));
        AddOperator(new PdfBox.Net.ContentStream.Operator.Graphics.EndCompatibilitySection(this));
    }
}
