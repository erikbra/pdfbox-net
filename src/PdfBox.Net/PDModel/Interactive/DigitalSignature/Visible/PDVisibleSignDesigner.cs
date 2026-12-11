/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/interactive/digitalsignature/visible/PDVisibleSignDesigner.java
 * PDFBOX_SOURCE_COMMIT: ccd281cfecedcc0ad39709bece5e67b19a54e8db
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

using PdfBox.Net.PDModel.Common;
using PdfBox.Net.Util;

namespace PdfBox.Net.PDModel.Interactive.DigitalSignature.Visible;

public class PDVisibleSignDesigner
{
    private float _xAxis;
    private float _yAxis;
    private float _imageWidth = 100;
    private float _imageHeight = 50;
    private float _pageHeight;
    private float _pageWidth;
    private string _signatureFieldName = "sig";
    private int[] _formatterRectangleParameters = [0, 0, 100, 50];
    private float _imageSizeInPercents = 100;
    private int _rotation;
    private bool _useUserSpaceCoordinates;
    private byte[]? _image;
    private string _signatureText = string.Empty;
    private AffineTransform _affineTransform = new();

    public PDVisibleSignDesigner(Stream imageStream)
    {
        ArgumentNullException.ThrowIfNull(imageStream);
        ReadImageStream(imageStream);
    }

    public PDVisibleSignDesigner(PDDocument document, Stream imageStream, int page)
        : this(imageStream)
    {
        CalculatePageSize(document, page);
    }

    public PDVisibleSignDesigner(string filename, Stream imageStream, int page)
        : this(imageStream)
    {
        using PDDocument document = PDDocument.Load(filename);
        CalculatePageSize(document, page);
    }

    private void CalculatePageSize(PDDocument document, int page)
    {
        if (page < 1)
        {
            throw new ArgumentException("First page of pdf is 1", nameof(page));
        }

        PDRectangle mediaBox = document.GetPage(page - 1).GetMediaBox();
        _pageHeight = mediaBox.GetHeight();
        _pageWidth = mediaBox.GetWidth();
        _imageSizeInPercents = 100;
        _rotation = document.GetPage(page - 1).GetRotation() % 360;
    }

    public PDVisibleSignDesigner Coordinates(float x, float y) => XAxis(x).YAxis(y);

    public PDVisibleSignDesigner AdjustForRotation()
    {
        switch (_rotation)
        {
            case 90:
            {
                float temp = _yAxis;
                _yAxis = _pageHeight - _xAxis - _imageWidth;
                _xAxis = temp;
                _affineTransform = new AffineTransform(0, _imageHeight / _imageWidth, -_imageWidth / _imageHeight, 0, _imageWidth, 0);
                (_imageHeight, _imageWidth) = (_imageWidth, _imageHeight);
                break;
            }
            case 180:
                _xAxis = _pageWidth - _xAxis - _imageWidth;
                _yAxis = _pageHeight - _yAxis - _imageHeight;
                _affineTransform = new AffineTransform(-1, 0, 0, -1, _imageWidth, _imageHeight);
                break;
            case 270:
            {
                float temp = _xAxis;
                _xAxis = _pageWidth - _yAxis - _imageHeight;
                _yAxis = temp;
                _affineTransform = new AffineTransform(0, -_imageHeight / _imageWidth, _imageWidth / _imageHeight, 0, 0, _imageHeight);
                (_imageHeight, _imageWidth) = (_imageWidth, _imageHeight);
                break;
            }
        }

        _formatterRectangleParameters[2] = (int)_imageWidth;
        _formatterRectangleParameters[3] = (int)_imageHeight;
        return this;
    }

    public PDVisibleSignDesigner SignatureImage(string path)
    {
        using FileStream input = File.OpenRead(path);
        ReadImageStream(input);
        return this;
    }

    public float GetxAxis() => _xAxis;
    public PDVisibleSignDesigner XAxis(float xAxis) { _xAxis = xAxis; return this; }
    public float GetyAxis() => _yAxis;
    public PDVisibleSignDesigner YAxis(float yAxis) { _yAxis = yAxis; return this; }

    /// <summary>
    /// Returns whether X and Y specify the lower-left corner in default page user space.
    /// By default Y is measured from the top of the template.
    /// </summary>
    public bool IsUseUserSpaceCoordinates() => _useUserSpaceCoordinates;

    /// <summary>
    /// Sets how the signature position is interpreted. By default Y is measured from the
    /// top of the template. With user-space coordinates the given X and Y are the lower-left
    /// corner of the signature rectangle in the unrotated page. The upper-right corner is
    /// X plus width and Y plus height. Page rotation is ignored when computing the rectangle.
    /// </summary>
    /// <param name="useUserSpaceCoordinates">Whether to use default page user space.</param>
    /// <returns>This visible signature configuration.</returns>
    public PDVisibleSignDesigner UseUserSpaceCoordinates(bool useUserSpaceCoordinates)
    {
        _useUserSpaceCoordinates = useUserSpaceCoordinates;
        return this;
    }

    public float GetWidth() => _imageWidth;
    public PDVisibleSignDesigner Width(float width)
    {
        _imageWidth = width;
        _formatterRectangleParameters[2] = (int)width;
        return this;
    }

    public float GetHeight() => _imageHeight;
    public PDVisibleSignDesigner Height(float height)
    {
        _imageHeight = height;
        _formatterRectangleParameters[3] = (int)height;
        return this;
    }

    public float GetTemplateHeight() => _pageHeight;

    public string GetSignatureFieldName() => _signatureFieldName;
    public PDVisibleSignDesigner SignatureFieldName(string signatureFieldName)
    {
        _signatureFieldName = signatureFieldName;
        return this;
    }

    public byte[]? GetImage() => _image is null ? null : (byte[])_image.Clone();

    public AffineTransform GetTransform() => _affineTransform.Clone();

    public PDVisibleSignDesigner Transform(AffineTransform affineTransform)
    {
        ArgumentNullException.ThrowIfNull(affineTransform);
        _affineTransform = affineTransform.Clone();
        return this;
    }

    public int[] GetFormatterRectangleParameters() => _formatterRectangleParameters;
    public PDVisibleSignDesigner FormatterRectangleParameters(int[] formatterRectangleParameters)
    {
        _formatterRectangleParameters = formatterRectangleParameters;
        return this;
    }

    public float GetPageWidth() => _pageWidth;
    public PDVisibleSignDesigner PageWidth(float pageWidth) { _pageWidth = pageWidth; return this; }
    public float GetPageHeight() => _pageHeight;

    public float GetImageSizeInPercents() => _imageSizeInPercents;
    public void ImageSizeInPercents(float imageSizeInPercents) => _imageSizeInPercents = imageSizeInPercents;

    public string GetSignatureText() => _signatureText;

    public PDVisibleSignDesigner SignatureText(string signatureText)
    {
        _signatureText = signatureText ?? string.Empty;
        return this;
    }

    public PDVisibleSignDesigner Zoom(float percent)
    {
        _imageHeight += (_imageHeight * percent) / 100;
        _imageWidth += (_imageWidth * percent) / 100;
        _formatterRectangleParameters[2] = (int)_imageWidth;
        _formatterRectangleParameters[3] = (int)_imageHeight;
        return this;
    }

    private void ReadImageStream(Stream stream)
    {
        using MemoryStream copy = new();
        stream.CopyTo(copy);
        _image = copy.ToArray();
    }
}
