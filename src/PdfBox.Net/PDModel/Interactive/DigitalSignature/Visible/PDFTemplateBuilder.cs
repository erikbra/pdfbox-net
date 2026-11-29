/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/interactive/digitalsignature/visible/PDFTemplateBuilder.java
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
using PdfBox.Net.PDModel.Common;
using PdfBox.Net.PDModel.Graphics.Form;
using PdfBox.Net.PDModel.Graphics.Image;
using PdfBox.Net.PDModel.Interactive.Form;
using PdfBox.Net.PDModel.Resources;
using PdfBox.Net.Util;

namespace PdfBox.Net.PDModel.Interactive.DigitalSignature.Visible;

public interface PDFTemplateBuilder
{
    void CreateAffineTransform(AffineTransform affineTransform);
    void CreatePage(PDVisibleSignDesigner properties);
    void CreateTemplate(PDPage page);
    void CreateAcroForm(PDDocument template);
    void CreateSignatureField(PDAcroForm acroForm);
    void CreateSignature(PDSignatureField pdSignatureField, PDPage page, string signerName);
    void CreateAcroFormDictionary(PDAcroForm acroForm, PDSignatureField signatureField);
    /// <summary>
    /// Creates the signature rectangle. By default Y is measured from the top of the template.
    /// When <see cref="PDVisibleSignDesigner.IsUseUserSpaceCoordinates"/> is true, X and Y
    /// are the lower-left corner in default user space on the unrotated page. The upper-right
    /// corner is X plus width and Y plus height. Page rotation is ignored.
    /// </summary>
    /// <param name="signatureField">The signature field the rectangle is added to.</param>
    /// <param name="properties">The properties used to create the rectangle.</param>
    void CreateSignatureRectangle(PDSignatureField signatureField, PDVisibleSignDesigner properties);
    void CreateProcSetArray();
    void CreateSignatureImage(PDDocument template, PDImageXObject image);
    void CreateFormatterRectangle(int[] parameters);
    void CreateHolderFormStream(PDDocument template);
    void CreateHolderFormResources();
    void CreateHolderForm(PDResources holderFormResources, PDStream holderFormStream, PDRectangle bbox);
    void CreateAppearanceDictionary(PDFormXObject holderForm, PDSignatureField signatureField);
    void CreateInnerFormStream(PDDocument template);
    void CreateInnerFormResource();
    void CreateInnerForm(PDResources innerFormResources, PDStream innerFormStream, PDRectangle bbox);
    void InsertInnerFormToHolderResources(PDFormXObject innerForm, PDResources holderFormResources);
    void CreateImageFormStream(PDDocument template);
    void CreateImageFormResources();
    void CreateImageForm(PDResources imageFormResources, PDResources innerFormResource, PDStream imageFormStream, PDRectangle bbox, AffineTransform affineTransform, PDImageXObject img);
    void CreateBackgroundLayerForm(PDResources innerFormResource, PDRectangle bbox);
    void InjectProcSetArray(PDFormXObject innerForm, PDPage page, PDResources innerFormResources, PDResources imageFormResources, PDResources holderFormResources, COSArray procSet);
    void InjectAppearanceStreams(PDStream holderFormStream, PDStream innerFormStream, PDStream imageFormStream, COSName imageFormName, COSName imageName, COSName innerFormName, PDVisibleSignDesigner properties);
    void CreateVisualSignature(PDDocument template);
    void CreateWidgetDictionary(PDSignatureField signatureField, PDResources holderFormResources);
    PDFTemplateStructure GetStructure();
    void CloseTemplate(PDDocument template);
    Stream BuildPDF(PDVisibleSignDesigner properties);
}
