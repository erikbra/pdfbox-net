/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 *
 * Focused tests for PDModel graphics color spaces introduced in issue #22.
 *
 * PORT_MODE: adapted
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
using PdfBox.Net.PDModel.Common.Function;
using PdfBox.Net.PDModel.Graphics.Color;
using PdfBox.Net.PDModel.Resources;

namespace PdfBox.Net.Tests;

public class ColorSpaceTest
{
    [Fact]
    public void DefaultRgbMayReferenceAnOrdinaryDeviceRgb()
    {
        COSName defaultRgb = COSName.GetPDFName("DefaultRGB");
        COSDictionary colorSpaces = new();
        colorSpaces.SetItem(defaultRgb, COSName.GetPDFName("DeviceRGB"));
        COSDictionary dictionary = new();
        dictionary.SetItem(COSName.COLORSPACE, colorSpaces);
        PDResources resources = new(dictionary);

        Assert.Same(PDDeviceRGB.Instance, resources.GetColorSpace(defaultRgb));
        Assert.False(resources.IsCreatingColorSpace(defaultRgb));
        Assert.Same(PDDeviceRGB.Instance, PDColorSpace.Create(COSName.GetPDFName("DeviceRGB"), resources));
    }

    [Fact]
    public void DefaultRgbCanBeResolvedThroughAnOrdinaryResourceAlias()
    {
        COSDictionary colorSpaces = new();
        colorSpaces.SetItem(COSName.GetPDFName("DefaultRGB"), COSName.GetPDFName("NamedRgb"));
        colorSpaces.SetItem(COSName.GetPDFName("NamedRgb"), COSName.GetPDFName("DeviceRGB"));
        COSDictionary dictionary = new();
        dictionary.SetItem(COSName.COLORSPACE, colorSpaces);
        var resources = new PdfBox.Net.PDModel.Resources.PDResources(dictionary);
        Assert.Same(PDDeviceRGB.Instance, PDColorSpace.Create(COSName.GetPDFName("DeviceRGB"), resources));
        Assert.Same(PDDeviceRGB.Instance, PDColorSpace.Create(COSName.GetPDFName("DeviceRGB"), resources));
    }

    [Fact]
    public void DeprecatedColorSpaceMethodsIgnoreWasDefault()
    {
        COSName defaultRgb = COSName.GetPDFName("DefaultRGB");
        COSName deviceRgb = COSName.GetPDFName("DeviceRGB");
        COSDictionary colorSpaces = new();
        colorSpaces.SetItem(defaultRgb, deviceRgb);
        COSDictionary dictionary = new();
        dictionary.SetItem(COSName.COLORSPACE, colorSpaces);
        var resources = new PdfBox.Net.PDModel.Resources.PDResources(dictionary);
#pragma warning disable CS0618 // Verify the retained PDFBox 3.0 overloads.
        Assert.Same(PDDeviceRGB.Instance, PDColorSpace.Create(deviceRgb, resources, false));
        Assert.Same(PDDeviceRGB.Instance, PDColorSpace.Create(deviceRgb, resources, true));
        Assert.Same(PDDeviceRGB.Instance, resources.GetColorSpace(defaultRgb, false));
        Assert.Same(PDDeviceRGB.Instance, resources.GetColorSpace(defaultRgb, true));
#pragma warning restore CS0618
    }

    [Fact]
    public void TristimulusReadsIndirectNumericValuesAndFormatsThem()
    {
        var values = COSArray.Of(0.5f, 1.25f, 2.5f);
        values.Set(0, new COSObject(new COSFloat(0.5f)));
        PDTristimulus tristimulus = new(values);
        Assert.Equal(0.5f, tristimulus.GetX());
        Assert.Equal(1.25f, tristimulus.GetY());
        Assert.Equal(2.5f, tristimulus.GetZ());
        Assert.Equal("PDTristimulus{0.5, 1.25, 2.5}", tristimulus.ToString());
    }

    [Fact]
    public void DeviceColorSpaces_ToRGB_ConvertExpectedValues()
    {
        Assert.Equal(new[] { 0.25f, 0.5f, 0.75f }, PDDeviceRGB.Instance.ToRGB([0.25f, 0.5f, 0.75f]));
        Assert.Equal(new[] { 0.6f, 0.6f, 0.6f }, PDDeviceGray.Instance.ToRGB([0.6f]));

        float[] cmykRgb = PDDeviceCMYK.Instance.ToRGB([0f, 1f, 1f, 0f]);
        Assert.Equal(1f, cmykRgb[0]);
        Assert.Equal(0f, cmykRgb[1]);
        Assert.Equal(0f, cmykRgb[2]);
    }

    [Fact]
    public void PDColorSpaceFactory_ResolvesByCOSNameAndCOSDictionary()
    {
        PDColorSpace fromName = PDColorSpaceFactory.Create(COSName.GetPDFName("DeviceRGB"));
        Assert.Same(PDDeviceRGB.Instance, fromName);

        var dict = new COSDictionary();
        dict.SetItem(COSName.COLORSPACE, COSName.GetPDFName("DeviceGray"));
        PDColorSpace fromDictionary = PDColorSpaceFactory.Create(dict);
        Assert.Same(PDDeviceGray.Instance, fromDictionary);
    }

    [Fact]
    public void PDColor_RoundTrip_AndPackedRGB()
    {
        var color = new PDColor([1f, 0f, 0f], PDDeviceRGB.Instance);
        Assert.Equal([1f, 0f, 0f], color.GetComponents());

        COSArray cos = color.ToCOSArray();
        Assert.Equal(3, cos.Size());
        Assert.Equal(0xFF0000, color.ToRGB());
    }

    [Fact]
    public void PDICCBased_UsesAlternateColorSpace_WhenProfileStreamProvided()
    {
        var profileStream = new COSStream();
        profileStream.SetInt(COSName.GetPDFName("N"), 3);
        profileStream.SetItem(COSName.GetPDFName("Alternate"), COSName.GetPDFName("DeviceRGB"));
        using (Stream output = profileStream.CreateOutputStream())
        {
            output.Write([0, 1, 2, 3, 4, 5]);
        }

        var array = new COSArray();
        array.Add(COSName.GetPDFName("ICCBased"));
        array.Add(profileStream);

        PDColorSpace colorSpace = PDColorSpaceFactory.Create(array, new PDResources());
        float[] rgb = colorSpace.ToRGB([0.1f, 0.2f, 0.3f]);

        Assert.Equal([0.1f, 0.2f, 0.3f], rgb);
    }

    [Fact]
    public void PDColorSpaceFactory_ResolvesResourceColorSpaces()
    {
        var colorSpaces = new COSDictionary();
        colorSpaces.SetItem(COSName.GetPDFName("Cs1"), COSName.GetPDFName("DeviceCMYK"));

        var resourcesDict = new COSDictionary();
        resourcesDict.SetItem(COSName.COLORSPACE, colorSpaces);
        var resources = new PDResources(resourcesDict);

        PDColorSpace cs = PDColorSpaceFactory.Create(COSName.GetPDFName("Cs1"), resources);
        Assert.Same(PDDeviceCMYK.Instance, cs);
    }

    [Fact]
    public void PDIndexed_Create_ValidatesParameters()
    {
        PDColorSpace baseColorSpace = PDDeviceRGB.Instance;
        byte[] lookupDataEmpty = new byte[5];
        const int highValue = 5;
        byte[] lookupData = COSString.ParseHex("AA1166112233000000FEDC014561FEDC34DA").GetBytes();

        Assert.Throws<ArgumentException>(() => PDIndexed.Create(baseColorSpace, 0, null));
        Assert.Throws<ArgumentException>(() => PDIndexed.Create(null, 0, lookupDataEmpty));
        Assert.Throws<ArgumentOutOfRangeException>(() => PDIndexed.Create(baseColorSpace, -1, lookupDataEmpty));
        Assert.Throws<ArgumentOutOfRangeException>(() => PDIndexed.Create(baseColorSpace, 256, lookupDataEmpty));
        Assert.Throws<ArgumentException>(() => PDIndexed.Create(baseColorSpace, highValue, lookupDataEmpty));

        PDIndexed indexed = PDIndexed.Create(baseColorSpace, highValue, lookupData);
        lookupData[0] = 0;
        float[] rgb = indexed.ToRGB([0]);

        Assert.Equal(170f / 255f, rgb[0], 6);
        Assert.Equal(17f / 255f, rgb[1], 6);
        Assert.Equal(102f / 255f, rgb[2], 6);
    }

    [Fact]
    public void PDSeparation_ConstructorBuildsColorSpaceAndFactoryDispatches()
    {
        PDFunctionType2 tintTransform = CreateType2Function(
            domain: [0f, 1f],
            range: [0f, 1f, 0f, 1f, 0f, 1f],
            c0: [1f, 1f, 1f],
            c1: [1f, 1f, 0f]);
        PDSeparation separation = new("Gold", PDDeviceRGB.Instance, tintTransform);

        Assert.Equal("Separation", separation.GetName());
        Assert.Equal("Gold", separation.GetColorSpaceName());

        COSArray cosArray = (COSArray)separation.GetCOSObject();
        Assert.Equal("Separation", ((COSName)cosArray.GetObject(0)!).GetName());
        Assert.Equal("Gold", ((COSName)cosArray.GetObject(1)!).GetName());
        Assert.Equal("DeviceRGB", ((COSName)cosArray.GetObject(2)!).GetName());

        PDColorSpace created = PDColorSpaceFactory.Create(cosArray);
        PDSeparation createdSeparation = Assert.IsType<PDSeparation>(created);
        Assert.Equal("Gold", createdSeparation.GetColorSpaceName());
        Assert.Equal([1f, 1f, 0.5f], createdSeparation.ToRGB([0.5f]));
    }

    [Fact]
    public void PDDeviceN_ConstructorBuildsColorSpaceAndFactoryDispatches()
    {
        PDFunctionType2 tintTransform = CreateType2Function(
            domain: [0f, 1f],
            range: [0f, 1f, 0f, 1f, 0f, 1f],
            c0: [1f, 1f, 1f],
            c1: [1f, 0f, 0f]);
        PDDeviceN deviceN = new(["SpotRed"], PDDeviceRGB.Instance, tintTransform);

        Assert.Equal("DeviceN", deviceN.GetName());
        Assert.Equal(1, deviceN.GetNumberOfComponents());
        Assert.Equal([1f], deviceN.GetInitialColor().GetComponents());

        COSArray cosArray = (COSArray)deviceN.GetCOSObject();
        Assert.Equal("DeviceN", ((COSName)cosArray.GetObject(0)!).GetName());
        COSArray names = Assert.IsType<COSArray>(cosArray.GetObject(1));
        Assert.Equal(["SpotRed"], names.ToCOSNameStringList());
        Assert.Equal("DeviceRGB", ((COSName)cosArray.GetObject(2)!).GetName());

        PDColorSpace created = PDColorSpaceFactory.Create(cosArray);
        PDDeviceN createdDeviceN = Assert.IsType<PDDeviceN>(created);
        Assert.Equal(1, createdDeviceN.GetNumberOfComponents());
        Assert.Equal([1f, 0.5f, 0.5f], createdDeviceN.ToRGB([0.5f]));
    }

    [Fact]
    public void PDSeparationAndPDDeviceN_CanBeRegisteredInResources()
    {
        PDFunctionType2 separationTint = CreateType2Function(
            domain: [0f, 1f],
            range: [0f, 1f, 0f, 1f, 0f, 1f],
            c0: [1f, 1f, 1f],
            c1: [1f, 1f, 0f]);
        PDSeparation separation = new("Gold", PDDeviceRGB.Instance, separationTint);

        PDFunctionType2 deviceNTint = CreateType2Function(
            domain: [0f, 1f],
            range: [0f, 1f, 0f, 1f, 0f, 1f],
            c0: [1f, 1f, 1f],
            c1: [1f, 0f, 0f]);
        PDDeviceN deviceN = new(["SpotRed"], PDDeviceRGB.Instance, deviceNTint);

        PDResources resources = new();
        COSName separationName = resources.Add(separation, "CS");
        COSName deviceNName = resources.Add(deviceN, "CS");

        Assert.True(resources.HasColorSpace(separationName));
        Assert.True(resources.HasColorSpace(deviceNName));

        PDColorSpace separationFromResources = resources.GetColorSpace(separationName);
        PDColorSpace deviceNFromResources = resources.GetColorSpace(deviceNName);

        Assert.IsType<PDSeparation>(separationFromResources);
        Assert.IsType<PDDeviceN>(deviceNFromResources);
        Assert.Equal([1f, 1f, 0.5f], separationFromResources.ToRGB([0.5f]));
        Assert.Equal([1f, 0.5f, 0.5f], deviceNFromResources.ToRGB([0.5f]));
    }

    private static PDFunctionType2 CreateType2Function(float[] domain, float[] range, float[] c0, float[] c1)
    {
        var dictionary = new COSDictionary();
        dictionary.SetInt(COSName.FUNCTION_TYPE, 2);
        dictionary.SetItem(COSName.DOMAIN, COSArray.Of(domain));
        dictionary.SetItem(COSName.RANGE, COSArray.Of(range));
        dictionary.SetItem(COSName.C0, COSArray.Of(c0));
        dictionary.SetItem(COSName.C1, COSArray.Of(c1));
        dictionary.SetInt(COSName.N, 1);
        return new PDFunctionType2(dictionary);
    }
}
