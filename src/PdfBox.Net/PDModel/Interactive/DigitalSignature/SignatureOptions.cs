/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/interactive/digitalsignature/SignatureOptions.java
 * PDFBOX_SOURCE_COMMIT: ccd281cfecedcc0ad39709bece5e67b19a54e8db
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
using PdfBox.Net.PdfParser;
using PdfBox.Net.PDModel.Interactive.DigitalSignature.Visible;

namespace PdfBox.Net.PDModel.Interactive.DigitalSignature;

public sealed partial class SignatureOptions : IDisposable
{
    public const int DEFAULT_SIGNATURE_SIZE = 0x2500;

    private COSDocument? _visualSignature;
    private int _preferredSignatureSize = DEFAULT_SIGNATURE_SIZE;
    private int _pageNo;

    public void SetPage(int pageNo) => _pageNo = pageNo;

    public int GetPage() => _pageNo;

    public void SetVisualSignature(FileInfo file)
    {
        ArgumentNullException.ThrowIfNull(file);
        using Stream input = file.OpenRead();
        SetVisualSignature(input);
    }

    public void SetVisualSignature(Stream input)
    {
        ArgumentNullException.ThrowIfNull(input);
        Dispose();
        using MemoryStream buffer = new();
        input.CopyTo(buffer);
        COSDocument document = new();
        try
        {
            PDFParser parser = new(buffer.ToArray(), document);
            _visualSignature = parser.Parse().Document;
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    public void SetVisualSignature(PDVisibleSigProperties visSignatureProperties)
    {
        ArgumentNullException.ThrowIfNull(visSignatureProperties);
        using Stream input = visSignatureProperties.GetVisibleSignature();
        SetVisualSignature(input);
    }

    public COSDocument? GetVisualSignature() => _visualSignature;

    public int GetPreferredSignatureSize() => _preferredSignatureSize;

    public void SetPreferredSignatureSize(int size)
    {
        if (size > 0)
        {
            _preferredSignatureSize = size;
        }
    }

    public void Dispose()
    {
        COSDocument? document = _visualSignature;
        _visualSignature = null;
        document?.Dispose();
    }
}
