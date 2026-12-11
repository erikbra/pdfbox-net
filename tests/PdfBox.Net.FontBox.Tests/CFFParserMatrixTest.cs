/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: fontbox/src/test/java/org/apache/fontbox/cff/CFFParserMatrixTest.java
 * PDFBOX_SOURCE_COMMIT: 70f789fba65b16a9321fc7c6c407ac6f6ad1e482
 * PORT_MODE: mechanical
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

using PdfBox.Net.FontBox.CFF;

namespace PdfBox.Net.FontBox.Tests;

public class CFFParserMatrixTest
{
    [Fact]
    public void ConcatenationMultipliesShearByTheSecondMatrixScale()
    {
        float[] destination = [1, 2, 3, 4, 5, 6];
        float[] additional = [7, 8, 9, 10, 11, 12];

        CFFParser.ConcatenateMatrix(destination, additional);

        Assert.Equal(new float[] { 25, 28, 57, 64, 100, 112 }, destination);
        Assert.Equal(new float[] { 7, 8, 9, 10, 11, 12 }, additional);
    }

    [Fact]
    public void ConcatenationWithIdentityPreservesDestination()
    {
        float[] destination = [2, 3, 4, 5, 6, 7];

        CFFParser.ConcatenateMatrix(destination, new float[] { 1, 0, 0, 1, 0, 0 });

        Assert.Equal(new float[] { 2, 3, 4, 5, 6, 7 }, destination);
    }
}
