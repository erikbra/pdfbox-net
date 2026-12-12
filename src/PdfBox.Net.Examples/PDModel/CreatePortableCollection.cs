/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: examples/src/main/java/org/apache/pdfbox/examples/pdmodel/CreatePortableCollection.java
 * PDFBOX_SOURCE_COMMIT: eeb5d611e0cea8beac3d7025a4dbccbef51d5caf
 * PORT_MODE: mechanical
 * PORT_LAST_SYNC_COMMIT: eeb5d611e0cea8beac3d7025a4dbccbef51d5caf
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

using System.Text;
using PdfBox.Net.COS;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Common;
using PdfBox.Net.PDModel.Common.FileSpecification;
using PdfBox.Net.PDModel.Font;

namespace PdfBox.Net.Examples.PDModel;

/// <summary>
/// This is an example on how to create a portable collection PDF, as described in the PDF 1.7
/// specification in chapter 12.3.5. It uses the COS methods because there are not any PD classes
/// yet. If you want to help, we'd need PDCollection, PDCollectionField, PDCollectionSort and
/// PDCollectionItem.
/// </summary>
public class CreatePortableCollection
{
    private CreatePortableCollection()
    {
    }

    /// <summary>
    /// Create a portable collection PDF with two files.
    /// </summary>
    /// <param name="file">The file to write the PDF to.</param>
    public void DoIt(string file)
    {
        using (PDDocument doc = new PDDocument())
        {
            PDPage page = new PDPage();
            doc.AddPage(page);

            using (PDPageContentStream contentStream = new PDPageContentStream(doc, page))
            {
                contentStream.BeginText();
                contentStream.SetFont(new PDType1Font(PDType1Font.FontName.HELVETICA), 12);
                contentStream.NewLineAtOffset(100, 700);
                contentStream.ShowText("Example of a portable collection");
                contentStream.EndText();
            }

            //embedded files are stored in a named tree
            PDEmbeddedFilesNameTreeNode efTree = new PDEmbeddedFilesNameTreeNode();

            PDComplexFileSpecification fs1 = new PDComplexFileSpecification();
            fs1.SetFile("Test1.txt");
            fs1.SetFileUnicode("Test1.txt");
            byte[] data1 = Encoding.Latin1.GetBytes("This is the contents of the first embedded file");
            using MemoryStream ms1 = new MemoryStream(data1);
            PDEmbeddedFile ef1 = new PDEmbeddedFile(doc, ms1, COSName.FLATE_DECODE);
            ef1.SetSubtype("text/plain");
            ef1.SetSize(data1.Length);
            ef1.SetCreationDate(DateTimeOffset.UtcNow);
            fs1.SetEmbeddedFile(ef1);
            fs1.SetEmbeddedFileUnicode(ef1);
            fs1.SetFileDescription("The first file");

            PDComplexFileSpecification fs2 = new PDComplexFileSpecification();
            fs2.SetFile("Test2.txt");
            fs2.SetFileUnicode("Test2.txt");
            byte[] data2 = Encoding.Latin1.GetBytes("This is the contents of the second embedded file");
            using MemoryStream ms2 = new MemoryStream(data2);
            PDEmbeddedFile ef2 = new PDEmbeddedFile(doc, ms2, COSName.FLATE_DECODE);
            ef2.SetSubtype("text/plain");
            ef2.SetSize(data2.Length);
            ef2.SetCreationDate(DateTimeOffset.UtcNow);
            fs2.SetEmbeddedFile(ef2);
            fs2.SetEmbeddedFileUnicode(ef2);
            fs2.SetFileDescription("The second file");

            PDEmbeddedFilesNameTreeNode treeNode = new PDEmbeddedFilesNameTreeNode();
            treeNode.SetNames(new Dictionary<string, PDComplexFileSpecification>
            {
                ["Attachment 1"] = fs1,
                ["Attachment 2"] = fs2,
            });
            efTree.SetKids(new List<PDNameTreeNode<PDComplexFileSpecification>> { treeNode });

            PDDocumentNameDictionary names = new PDDocumentNameDictionary(doc.GetDocumentCatalog());
            names.SetEmbeddedFiles(efTree);
            doc.GetDocumentCatalog().SetNames(names);
            doc.GetDocumentCatalog().SetPageMode(PageMode.UseAttachments);

            // create collection directory
            COSDictionary collectionDic = new COSDictionary();
            COSDictionary schemaDict = new COSDictionary();
            schemaDict.SetItem(COSName.TYPE, COSName.GetPDFName("CollectionSchema"));
            COSDictionary sortDic = new COSDictionary();
            sortDic.SetItem(COSName.TYPE, COSName.GetPDFName("CollectionSort"));
            sortDic.SetString(COSName.A, "true"); // sort ascending
            // "it identifies a field described in the parent collection dictionary"
            // sort by field 2
            sortDic.SetItem(COSName.S, COSName.GetPDFName("fieldtwo"));
            collectionDic.SetItem(COSName.TYPE, COSName.GetPDFName("Collection"));
            collectionDic.SetItem(COSName.GetPDFName("Schema"), schemaDict);
            collectionDic.SetItem(COSName.GetPDFName("Sort"), sortDic);
            collectionDic.SetItem(COSName.GetPDFName("View"), COSName.D); // Details mode
            COSDictionary fieldDict1 = new COSDictionary();
            fieldDict1.SetItem(COSName.TYPE, COSName.GetPDFName("CollectionField"));
            fieldDict1.SetItem(COSName.SUBTYPE, COSName.S); // type: text field
            fieldDict1.SetString(COSName.N, "field header one (description)"); // header text
            fieldDict1.SetInt(COSName.GetPDFName("O"), 1); // order on the screen
            COSDictionary fieldDict2 = new COSDictionary();
            fieldDict2.SetItem(COSName.TYPE, COSName.GetPDFName("CollectionField"));
            fieldDict2.SetItem(COSName.SUBTYPE, COSName.S); // type: text field
            fieldDict2.SetString(COSName.N, "field header two (name)");
            fieldDict2.SetInt(COSName.GetPDFName("O"), 2);
            COSDictionary fieldDict3 = new COSDictionary();
            fieldDict3.SetItem(COSName.TYPE, COSName.GetPDFName("CollectionField"));
            fieldDict3.SetItem(COSName.SUBTYPE, COSName.N); // type: number field
            fieldDict3.SetString(COSName.N, "field header three (size)");
            fieldDict3.SetInt(COSName.GetPDFName("O"), 3);
            schemaDict.SetItem("fieldone", fieldDict1); // field name (this is a key)
            schemaDict.SetItem("fieldtwo", fieldDict2);
            schemaDict.SetItem("fieldthree", fieldDict3);
            COSDictionary catalog = (COSDictionary)doc.GetDocumentCatalog().GetCOSObject();
            catalog.SetItem(COSName.GetPDFName("Collection"), collectionDic);
            doc.GetDocumentCatalog().SetVersion("1.7");

            // collection item dictionary with fields for 1st file
            COSDictionary ciDict1 = new COSDictionary();
            ciDict1.SetItem(COSName.TYPE, COSName.GetPDFName("CollectionItem"));
            // use the field names from earlier
            ciDict1.SetString("fieldone", fs1.GetFileDescription());
            ciDict1.SetString("fieldtwo", fs1.GetFile());
            ciDict1.SetInt("fieldthree", fs1.GetEmbeddedFile()!.GetSize());
            fs1.GetCOSObject().SetItem(COSName.GetPDFName("CI"), ciDict1);

            // collection item dictionary with fields for 2nd file
            COSDictionary ciDict2 = new COSDictionary();
            ciDict2.SetItem(COSName.TYPE, COSName.GetPDFName("CollectionItem"));
            // use the field names from earlier
            ciDict2.SetString("fieldone", fs2.GetFileDescription());
            ciDict2.SetString("fieldtwo", fs2.GetFile());
            ciDict2.SetInt("fieldthree", fs2.GetEmbeddedFile()!.GetSize());
            fs2.GetCOSObject().SetItem(COSName.GetPDFName("CI"), ciDict2);

            doc.Save(file);
        }
    }

    public static void Main(string[] args)
    {
        CreatePortableCollection app = new CreatePortableCollection();
        if (args.Length != 1)
        {
            app.Usage();
        }
        else
        {
            app.DoIt(args[0]);
        }
    }

    private void Usage()
    {
        Console.Error.WriteLine("usage: CreatePortableCollection <output-file>");
    }
}
