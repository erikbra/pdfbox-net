/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: tools/src/main/java/org/apache/pdfbox/tools/PDFMerger.java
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

public static class PDFMerger
{
    public static void Merge(string destinationFileName, params string[] sourceFiles)
        => Merge(destinationFileName, sourceFiles, password: null);

    /// <summary>Merges PDFs and preserves the permissions shared by the encrypted inputs.</summary>
    public static void Merge(string destinationFileName, string[] sourceFiles, string? password,
        string? ownerPassword = null, TextWriter? messages = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationFileName);
        ArgumentNullException.ThrowIfNull(sourceFiles);

        if (sourceFiles.Length == 0)
        {
            return;
        }

        PDFMergerUtility merger = new();
        OutputEncryption encryption = new(password, ownerPassword);
        using PDDocument destination = new();
        foreach (string sourceFile in sourceFiles)
        {
            using PDDocument source = Loader.LoadPDF(sourceFile, ownerPassword ?? password);
            if (ownerPassword is not null && !OutputEncryption.IsOwner(source))
            {
                throw new ArgumentException($"Error: The owner password is not correct for {sourceFile}.");
            }
            if (!source.GetCurrentAccessPermission().CanAssembleDocument())
            {
                throw new ArgumentException($"You do not have permission to merge {sourceFile}.");
            }

            encryption.AddInput(source);
            merger.AppendDocument(destination, source);
        }

        encryption.Apply(destination, messages ?? Console.Error);
        destination.Save(destinationFileName);
    }
}
