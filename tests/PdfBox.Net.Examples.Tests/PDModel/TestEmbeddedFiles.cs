// PDFBOX_SOURCE_PATH: examples/src/test/java/org/apache/pdfbox/examples/pdmodel/TestEmbeddedFiles.java
// PDFBOX_SOURCE_COMMIT: eeb5d611e0cea8beac3d7025a4dbccbef51d5caf
// PORT_MODE: adapted
// PORT_LAST_SYNC_COMMIT: eeb5d611e0cea8beac3d7025a4dbccbef51d5caf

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

using System.Text;
using PdfBox.Net;
using PdfBox.Net.COS;
using PdfBox.Net.Examples.PDModel;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Common;
using PdfBox.Net.PDModel.Common.FileSpecification;

namespace PdfBox.Net.Examples.Tests.PDModel;

/// <summary>
/// Test for EmbeddedFiles, ExtractEmbeddedFiles and CreatePortableCollection examples.
/// The portable collection test also checks the PDF dictionaries after reload.
/// </summary>
public class TestEmbeddedFiles
{
    private static readonly string OutputDir =
        Path.Combine(Path.GetTempPath(), "pdfbox-examples-embedded-tests");

    public TestEmbeddedFiles()
    {
        Directory.CreateDirectory(OutputDir);
    }

    /// <summary>
    /// Verifies that EmbeddedFiles.DoIt() creates a PDF containing an embedded file
    /// with the expected name and content.
    /// </summary>
    [Fact]
    public void TestEmbeddedFilesStructure()
    {
        string outputFile = Path.Combine(OutputDir, $"EmbeddedFile-{Guid.NewGuid():N}.pdf");

        EmbeddedFiles.Main(new string[] { outputFile });

        Assert.True(File.Exists(outputFile));

        using (PDDocument doc = Loader.LoadPDF(outputFile))
        {
            PDDocumentNameDictionary names = new PDDocumentNameDictionary(doc.GetDocumentCatalog());
            PDEmbeddedFilesNameTreeNode? efTree = names.GetEmbeddedFiles();
            Assert.NotNull(efTree);

            // Collect all embedded files from the tree
            var allFiles = new List<(string Key, PDComplexFileSpecification Spec)>();
            CollectFiles(efTree, allFiles);

            Assert.NotEmpty(allFiles);

            // The embedded file content should match what EmbeddedFiles.DoIt() wrote.
            string expectedContent = "This is the contents of the embedded file";
            bool found = allFiles.Any(entry =>
            {
                PDEmbeddedFile? ef = entry.Spec.GetEmbeddedFile();
                if (ef == null) return false;
                string content = Encoding.Latin1.GetString(ef.ToByteArray());
                return content == expectedContent;
            });
            Assert.True(found, "Expected embedded file with the correct content was not found.");
        }

        File.Delete(outputFile);
    }

    /// <summary>
    /// Verifies the collection schema, sort order and both attachment records after reload.
    /// </summary>
    [Fact]
    public void TestCreatePortableCollectionStructure()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("pdfbox-collection-");
        string outputFile = Path.Combine(directory.FullName, "PortableCollection.pdf");
        try
        {
            string[] args = { outputFile };
            CreatePortableCollection.Main(args);
            ExtractEmbeddedFiles.Main(args);
            Assert.Equal("This is the contents of the first embedded file",
                File.ReadAllText(Path.Combine(directory.FullName, "Test1.txt"), Encoding.ASCII));
            Assert.Equal("This is the contents of the second embedded file",
                File.ReadAllText(Path.Combine(directory.FullName, "Test2.txt"), Encoding.ASCII));

            using PDDocument doc = Loader.LoadPDF(outputFile);
            PDDocumentCatalog catalog = doc.GetDocumentCatalog();
            Assert.Equal("1.7", catalog.GetVersion());
            Assert.Equal(PageMode.UseAttachments, catalog.GetPageMode());
            COSDictionary catalogDict = Assert.IsType<COSDictionary>(catalog.GetCOSObject());
            COSDictionary collection = Assert.IsType<COSDictionary>(catalogDict.GetDictionaryObject("Collection"));
            Assert.Equal("Collection", collection.GetNameAsString(COSName.TYPE));
            Assert.Equal("D", collection.GetNameAsString("View"));
            COSDictionary schema = Assert.IsType<COSDictionary>(collection.GetDictionaryObject("Schema"));
            Assert.Equal("CollectionSchema", schema.GetNameAsString(COSName.TYPE));
            AssertField(schema, "fieldone", "S", 1, "field header one (description)");
            AssertField(schema, "fieldtwo", "S", 2, "field header two (name)");
            AssertField(schema, "fieldthree", "N", 3, "field header three (size)");
            COSDictionary sort = Assert.IsType<COSDictionary>(collection.GetDictionaryObject("Sort"));
            Assert.Equal("CollectionSort", sort.GetNameAsString(COSName.TYPE));
            Assert.Equal("fieldtwo", sort.GetNameAsString(COSName.S));
            Assert.Equal("true", sort.GetString(COSName.A));

            PDDocumentNameDictionary names = new PDDocumentNameDictionary(catalog);
            PDEmbeddedFilesNameTreeNode? efTree = names.GetEmbeddedFiles();
            Assert.NotNull(efTree);
            var allFiles = new List<(string Key, PDComplexFileSpecification Spec)>();
            CollectFiles(efTree, allFiles);
            Assert.Equal(2, allFiles.Count);
            AssertItem(Assert.Single(allFiles, e => e.Key == "Attachment 1").Spec, "Test1.txt", "first");
            AssertItem(Assert.Single(allFiles, e => e.Key == "Attachment 2").Spec, "Test2.txt", "second");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static void AssertField(COSDictionary schema, string key, string subtype, int order, string header)
    {
        COSDictionary field = Assert.IsType<COSDictionary>(schema.GetDictionaryObject(key));
        Assert.Equal("CollectionField", field.GetNameAsString(COSName.TYPE));
        Assert.Equal(subtype, field.GetNameAsString(COSName.SUBTYPE));
        Assert.Equal(order, field.GetInt("O"));
        Assert.Equal(header, field.GetString(COSName.N));
    }

    private static void AssertItem(PDComplexFileSpecification spec, string filename, string ordinal)
    {
        PDEmbeddedFile? file = spec.GetEmbeddedFile();
        Assert.NotNull(file);
        Assert.Equal(filename, spec.GetFile());
        COSDictionary item = Assert.IsType<COSDictionary>(spec.GetCOSObject().GetDictionaryObject("CI"));
        Assert.Equal("CollectionItem", item.GetNameAsString(COSName.TYPE));
        Assert.Equal($"The {ordinal} file", item.GetString("fieldone"));
        Assert.Equal(filename, item.GetString("fieldtwo"));
        Assert.Equal(file.ToByteArray().Length, item.GetInt("fieldthree"));
    }

    private static void CollectFiles(
        PDNameTreeNode<PDComplexFileSpecification> node,
        List<(string, PDComplexFileSpecification)> result)
    {
        IReadOnlyDictionary<string, PDComplexFileSpecification>? namesMap = node.GetNames();
        if (namesMap != null)
        {
            foreach (var entry in namesMap)
                result.Add((entry.Key, entry.Value));
        }

        IList<PDNameTreeNode<PDComplexFileSpecification>>? kids = node.GetKids();
        if (kids != null)
        {
            foreach (var kid in kids)
                CollectFiles(kid, result);
        }
    }
}
