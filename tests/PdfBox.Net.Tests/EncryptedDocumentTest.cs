/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: tools/src/test/java/org/apache/pdfbox/tools/EncryptedDocumentTest.java
 * PDFBOX_SOURCE_COMMIT: afe361414aa555337e1910df24c08d56227ff1fc
 * PORT_MODE: native-test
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


using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Encryption;
using PdfBox.Net.PDModel.Fdf;
using PdfBox.Net.PDModel.Interactive.Form;
using PdfBox.Net.Tools;

namespace PdfBox.Net.Tests;

public sealed class EncryptedDocumentTest : IDisposable
{
    private const string OwnerPassword = "owner-secret";
    private const string UserPassword = "user-secret";
    private readonly DirectoryInfo _files = Directory.CreateTempSubdirectory("pdfbox-encrypted-tools-");

    public void Dispose() => _files.Delete(recursive: true);

    [Fact]
    public void SplitPreservesInputPermissionsAndBothPasswords()
    {
        AccessPermission permissions = new();
        permissions.SetCanExtractContent(false);
        string input = CreateEncrypted("split-source.pdf", permissions);
        using StringWriter messages = new();

        string outputPrefix = Path.Combine(_files.FullName, "split");
        int code = PDFBox.Run(["split", "-i", input, "-outputPrefix", outputPrefix, "-password",
            UserPassword, "-ownerPassword", OwnerPassword], error: messages);

        Assert.True(code == 0, messages.ToString());
        string output = outputPrefix + "-1.pdf";
        AssertUserAccess(output, permissions);
        using PDDocument owner = Loader.LoadPDF(output, OwnerPassword);
        Assert.False(owner.GetCurrentAccessPermission().IsReadOnly());
    }

    [Fact]
    public void MergeKeepsOnlyPermissionsSharedByInputs()
    {
        AccessPermission firstPermissions = new();
        firstPermissions.SetCanExtractContent(false);
        AccessPermission secondPermissions = new();
        secondPermissions.SetCanModify(false);
        string first = CreateEncrypted("first.pdf", firstPermissions);
        string second = CreateEncrypted("second.pdf", secondPermissions);
        string output = Path.Combine(_files.FullName, "merged.pdf");
        using StringWriter messages = new();

        int code = PDFBox.Run(["merge", "-i", first, second, "-o", output, "-password", UserPassword],
            error: messages);

        Assert.True(code == 0, messages.ToString());
        AccessPermission expected = new(firstPermissions.GetPermissionBytes() & secondPermissions.GetPermissionBytes());
        AssertUserAccess(output, expected);
        using PDDocument merged = Loader.LoadPDF(output, UserPassword);
        Assert.Equal(2, merged.GetNumberOfPages());
    }

    [Fact]
    public void FormImportPreservesEncryptionAndRespectsExtractionPermission()
    {
        AccessPermission permissions = new();
        permissions.SetCanExtractContent(false);
        string input = CreateEncrypted("form.pdf", permissions);
        string data = Path.Combine(_files.FullName, "form.fdf");
        string output = Path.Combine(_files.FullName, "updated.pdf");
        string export = Path.Combine(_files.FullName, "export.fdf");
        using (FDFDocument fdf = new())
        {
            fdf.Save(data);
        }
        using StringWriter messages = new();

        int importCode = PDFBox.Run(["import:fdf", "-i", input, "--data", data,
            "-o", output, "-password", UserPassword], error: messages);
        int exportCode = PDFBox.Run(["export:fdf", "-i", output, "-o", export,
            "-password", UserPassword], error: messages);

        Assert.Equal(0, importCode);
        Assert.Equal(1, exportCode);
        Assert.False(File.Exists(export));
        AssertUserAccess(output, permissions);
    }

    [Fact]
    public void DecompressWithOwnerPasswordProducesAnUnencryptedDocument()
    {
        string input = CreateEncrypted("compressed.pdf", new AccessPermission());
        string output = Path.Combine(_files.FullName, "decompressed.pdf");
        using StringWriter messages = new();

        int code = PDFBox.Run(["decompress", "-i", input, "-o", output, "-password",
            OwnerPassword], error: messages);

        Assert.Equal(0, code);
        using PDDocument decompressed = Loader.LoadPDF(output);
        Assert.False(decompressed.IsEncrypted());
        Assert.Equal(1, decompressed.GetNumberOfPages());
    }

    [Fact]
    public void OverlayPreservesEncryptionAndInputPermissions()
    {
        AccessPermission permissions = new();
        permissions.SetCanPrint(false);
        string input = CreateEncrypted("input.pdf", permissions);
        string over = CreateEncrypted("overlay.pdf", new AccessPermission());
        string output = Path.Combine(_files.FullName, "overlaid.pdf");
        using StringWriter messages = new();

        int code = PDFBox.Run(["overlay", "-i", input, "-default", over, "-o", output, "-password",
            UserPassword], error: messages);

        Assert.True(code == 0, messages.ToString());
        AssertUserAccess(output, permissions);
    }

    private string CreateEncrypted(string name, AccessPermission permissions)
    {
        string file = Path.Combine(_files.FullName, name);
        using PDDocument document = new();
        PDPage page = new();
        document.AddPage(page);
        using (PDPageContentStream content = new(document, page))
        {
            content.AddRect(10, 10, 20, 20);
            content.Fill();
        }
        document.GetDocumentCatalog().SetAcroForm(new PDAcroForm(document));
        StandardProtectionPolicy policy = new(OwnerPassword, UserPassword, permissions);
        policy.SetEncryptionKeyLength(256);
        document.Protect(policy);
        document.Save(file);
        return file;
    }

    private static void AssertUserAccess(string path, AccessPermission expected)
    {
        using PDDocument document = Loader.LoadPDF(path, UserPassword);
        Assert.True(document.IsEncrypted());
        AccessPermission actual = document.GetCurrentAccessPermission();
        Assert.True(actual.IsReadOnly());
        Assert.Equal(expected.GetPermissionBytes(), actual.GetPermissionBytes());
    }
}
