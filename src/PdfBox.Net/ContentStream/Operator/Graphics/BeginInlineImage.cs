/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/contentstream/operator/graphics/BeginInlineImage.java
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

using PdfBox.Net.COS;
using PdfBox.Net.ContentStream;
using PdfBox.Net.PDModel.Graphics.Image;

namespace PdfBox.Net.ContentStream.Operator.Graphics;

public sealed class BeginInlineImage : OperatorProcessor
{
    public BeginInlineImage(PDFStreamEngine context) : base(OperatorName.BEGIN_INLINE_IMAGE, context) { }

    public override void Process(Operator op, IList<COSBase> operands)
    {
        if (op.GetImageParameters() is COSDictionary parameters &&
            op.GetImageData() is byte[] data &&
            Context is PDFGraphicsStreamEngine graphics)
        {
            // Only image masks are painted where colour is supplied externally.
            if (!parameters.GetBoolean(COSName.GetPDFName("IM"), COSName.IMAGE_MASK, false) &&
                !graphics.IsShouldProcessColorOperators())
            {
                return;
            }
            PDInlineImage image = new(parameters, data, Context.GetResources());
            if (!image.IsEmpty())
            {
                graphics.DrawImage(image);
            }
            return;
        }

        Context.BeginInlineImage();
    }
}
