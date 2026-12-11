/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: tools/src/main/java/org/apache/pdfbox/tools/OverlayPDF.java
 * PDFBOX_SOURCE_COMMIT: ccd281cfecedcc0ad39709bece5e67b19a54e8db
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

using PdfBox.Net.MultiPdf;
using PdfBox.Net.PDModel;

namespace PdfBox.Net.Tools;

public static class OverlayPDF
{
    public static void Apply(string inputFile, string overlayFile, string outputFile)
        => Apply(inputFile, overlayFile, outputFile, password: null);

    /// <summary>Applies the default overlay and preserves any input encryption restrictions.</summary>
    public static void Apply(string inputFile, string overlayFile, string outputFile, string? password,
        string? ownerPassword = null, TextWriter? messages = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(overlayFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputFile);

        using PDDocument input = Loader.LoadPDF(inputFile, ownerPassword ?? password);
        using PDDocument overlayDocument = Loader.LoadPDF(overlayFile, ownerPassword ?? password);
        if (ownerPassword is not null && (!OutputEncryption.IsOwner(input) || !OutputEncryption.IsOwner(overlayDocument)))
        {
            throw new ArgumentException("Error: The owner password is not correct.");
        }
        if (!input.GetCurrentAccessPermission().CanModify())
        {
            throw new ArgumentException($"You do not have permission to modify {inputFile}.");
        }
        if (!overlayDocument.GetCurrentAccessPermission().CanExtractContent())
        {
            throw new ArgumentException($"You do not have permission to use {overlayFile} as an overlay.");
        }

        OutputEncryption encryption = new(password, ownerPassword);
        encryption.AddInput(input);
        encryption.AddInput(overlayDocument);
        using Overlay overlay = new()
        {
            InputPDF = input,
            DefaultOverlayPDF = overlayDocument,
        };

        PDDocument result = overlay.OverlayDocuments(new Dictionary<int, PDDocument>());
        encryption.Apply(result, messages ?? Console.Error);
        result.Save(outputFile);
    }
}
