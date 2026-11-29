/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/fdf/FDFAnnotationInk.java
 * PDFBOX_SOURCE_COMMIT: ccd281cfecedcc0ad39709bece5e67b19a54e8db
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: 90275c4c8adc779dca4cde73c1fd50fbd288d48e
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
using System.Xml;

namespace PdfBox.Net.PDModel.Fdf;

public class FDFAnnotationInk : FDFAnnotation
{
    private static ILogger<FDFAnnotationInk> LOG => PdfBoxLogging.CreateLogger<FDFAnnotationInk>();

    private static readonly COSName InkListName = COSName.GetPDFName("InkList");

    public const string Subtype = "Ink";

    public FDFAnnotationInk()
    {
        Annot.SetName(COSName.SUBTYPE, Subtype);
    }

    public FDFAnnotationInk(COSDictionary annotation)
        : base(annotation)
    {
    }

    public FDFAnnotationInk(XmlElement element)
        : base(element)
    {
        Annot.SetName(COSName.SUBTYPE, Subtype);

        XmlElement? inkListElement = FirstChildElement(element, "inklist");
        if (inkListElement is null)
        {
            throw new IOException("Error: missing element 'gesture'");
        }

        List<float[]> inkList = [];
        foreach (XmlElement gestureElement in ChildElements(inkListElement, "gesture"))
        {
            string gesture = gestureElement.InnerText;
            string[] gestureValues = SplitLikeJava(gesture, ',', ';');
            inkList.Add(ParseFloats(gestureValues));
        }

        if (inkList.Count == 0)
        {
            throw new IOException("Error: missing element 'gesture'");
        }

        SetInkList(inkList);
    }

    /// <summary>
    /// Sets the paths making up the freehand scribble. Each array represents a stroked path of
    /// alternating horizontal and vertical coordinates in default user space.
    /// </summary>
    /// <param name="inkList">The paths that make up the annotation.</param>
    public void SetInkList(IList<float[]> inkList)
    {
        COSArray value = new();
        foreach (float[] item in inkList)
        {
            value.Add(COSArray.Of(item));
        }

        Annot.SetItem(InkListName, value);
    }

    public List<float[]>? GetInkList()
    {
        COSArray? array = Annot.GetCOSArray(InkListName);
        if (array is null)
        {
            return null;
        }

        List<float[]> result = new(array.Size());
        for (int i = 0; i < array.Size(); i++)
        {
            if (array.GetObject(i) is COSArray values)
            {
                result.Add(values.ToFloatArray());
            }
        }

        return result;
    }
}
