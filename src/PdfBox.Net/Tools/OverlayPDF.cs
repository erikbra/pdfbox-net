/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: tools/src/main/java/org/apache/pdfbox/tools/OverlayPDF.java
 * PDFBOX_SOURCE_COMMIT: ccd281cfecedcc0ad39709bece5e67b19a54e8db
 * PORT_MODE: adapted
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

using PdfBox.Net.MultiPdf;
using PdfBox.Net.PDModel;

namespace PdfBox.Net.Tools;

public static class OverlayPDF
{
    public static int Run(string[] args, TextWriter? error = null)
    {
        error ??= Console.Error;
        try
        {
            OverlayOptions options = ParseOptions(args);
            Apply(options, error);
            return 0;
        }
        catch (ArgumentException ex)
        {
            return ToolSupport.Usage(error, ex.Message);
        }
        catch (IOException ex)
        {
            return ToolSupport.IoError(error, "overlaying PDF document", ex);
        }
    }

    public static void Apply(string inputFile, string overlayFile, string outputFile)
        => Apply(inputFile, overlayFile, outputFile, password: null);

    /// <summary>Applies the default overlay and preserves any input encryption restrictions.</summary>
    public static void Apply(string inputFile, string overlayFile, string outputFile, string? password,
        string? ownerPassword = null, TextWriter? messages = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(overlayFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputFile);

        Apply(new OverlayOptions(inputFile, outputFile, overlayFile, null, null, null, null, null,
            Overlay.Position.BACKGROUND, false, [], password, ownerPassword), messages ?? Console.Error);
    }

    private static void Apply(OverlayOptions options, TextWriter messages)
    {
        Dictionary<string, PDDocument> overlayDocuments = new(StringComparer.Ordinal);
        using PDDocument input = Loader.LoadPDF(options.InputFile, options.OwnerPassword ?? options.Password);
        if (options.OwnerPassword is not null && !OutputEncryption.IsOwner(input))
        {
            throw new ArgumentException($"Error: The owner password is not correct for {options.InputFile}.");
        }
        if (!input.GetCurrentAccessPermission().CanModify())
        {
            throw new ArgumentException($"You do not have permission to modify {options.InputFile}.");
        }

        OutputEncryption encryption = new(options.Password, options.OwnerPassword);
        encryption.AddInput(input);
        try
        {
            using Overlay overlay = new()
            {
                InputPDF = input,
                DefaultOverlayPDF = LoadOverlay(options.DefaultOverlayFile),
                FirstPageOverlayPDF = LoadOverlay(options.FirstPageOverlayFile),
                LastPageOverlayPDF = LoadOverlay(options.LastPageOverlayFile),
                OddPageOverlayPDF = LoadOverlay(options.OddPageOverlayFile),
                EvenPageOverlayPDF = LoadOverlay(options.EvenPageOverlayFile),
                AllPagesOverlayPDF = LoadOverlay(options.AllPagesOverlayFile),
                OverlayPosition = options.Position,
                AdjustRotation = options.AdjustRotation,
            };

            Dictionary<int, PDDocument> specificPages = [];
            foreach ((int page, string path) in options.SpecificPageOverlayFile)
            {
                specificPages[page] = LoadOverlay(path)!;
            }

            PDDocument result = overlay.OverlayDocuments(specificPages);
            encryption.Apply(result, messages);
            result.Save(options.OutputFile);
        }
        finally
        {
            foreach (PDDocument document in overlayDocuments.Values)
            {
                document.Dispose();
            }
        }

        PDDocument? LoadOverlay(string? path)
        {
            if (path is null)
            {
                return null;
            }
            if (overlayDocuments.TryGetValue(path, out PDDocument? document))
            {
                return document;
            }

            document = Loader.LoadPDF(path, options.OwnerPassword ?? options.Password);
            overlayDocuments.Add(path, document);
            if (options.OwnerPassword is not null && !OutputEncryption.IsOwner(document))
            {
                throw new ArgumentException($"Error: The owner password is not correct for {path}.");
            }
            if (!document.GetCurrentAccessPermission().CanExtractContent())
            {
                throw new ArgumentException($"You do not have permission to use {path} as an overlay.");
            }
            encryption.AddInput(document);
            return document;
        }
    }

    private static OverlayOptions ParseOptions(string[]? args)
    {
        args ??= [];
        string? input = null;
        string? output = null;
        string? defaultOverlay = null;
        string? first = null;
        string? last = null;
        string? odd = null;
        string? even = null;
        string? allPages = null;
        string? password = null;
        string? ownerPassword = null;
        Overlay.Position position = Overlay.Position.BACKGROUND;
        bool adjustRotation = false;
        Dictionary<int, string> pageOverlays = [];

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "-i":
                case "--input":
                    input = ToolSupport.ReadOptionValue(args, ref i, arg);
                    break;
                case "-o":
                case "--output":
                    output = ToolSupport.ReadOptionValue(args, ref i, arg);
                    break;
                case "-password":
                    password = ToolSupport.ReadOptionValue(args, ref i, arg);
                    break;
                case "-ownerPassword":
                    ownerPassword = ToolSupport.ReadOptionValue(args, ref i, arg);
                    break;
                case "-default":
                    defaultOverlay = ToolSupport.ReadOptionValue(args, ref i, arg);
                    break;
                case "-first":
                    first = ToolSupport.ReadOptionValue(args, ref i, arg);
                    break;
                case "-last":
                    last = ToolSupport.ReadOptionValue(args, ref i, arg);
                    break;
                case "-odd":
                    odd = ToolSupport.ReadOptionValue(args, ref i, arg);
                    break;
                case "-even":
                    even = ToolSupport.ReadOptionValue(args, ref i, arg);
                    break;
                case "-useAllPages":
                    allPages = ToolSupport.ReadOptionValue(args, ref i, arg);
                    break;
                case "-page":
                    int page = ToolSupport.ReadIntOption(args, ref i, arg);
                    string overlayFile = ToolSupport.ReadOptionValue(args, ref i, arg);
                    pageOverlays[page] = overlayFile;
                    break;
                case "-position":
                    if (!Enum.TryParse(ToolSupport.ReadOptionValue(args, ref i, arg), ignoreCase: true, out position))
                    {
                        throw new ArgumentException("Position must be FOREGROUND or BACKGROUND.");
                    }
                    break;
                case "-adjustRotation":
                    adjustRotation = true;
                    break;
                default:
                    throw new ArgumentException($"Unknown option: {arg}");
            }
        }

        if (string.IsNullOrWhiteSpace(input))
        {
            throw new ArgumentException("Missing required option -i/--input.");
        }

        if (string.IsNullOrWhiteSpace(output))
        {
            throw new ArgumentException("Missing required option -o/--output.");
        }

        if (defaultOverlay is null && first is null && last is null && odd is null && even is null && allPages is null && pageOverlays.Count == 0)
        {
            throw new ArgumentException("Missing overlay source; specify -default, -first, -last, -odd, -even, -useAllPages, or -page.");
        }

        return new OverlayOptions(
            input,
            output,
            defaultOverlay,
            first,
            last,
            odd,
            even,
            allPages,
            position,
            adjustRotation,
            pageOverlays,
            password,
            ownerPassword);
    }

    private sealed record OverlayOptions(
        string InputFile,
        string OutputFile,
        string? DefaultOverlayFile,
        string? FirstPageOverlayFile,
        string? LastPageOverlayFile,
        string? OddPageOverlayFile,
        string? EvenPageOverlayFile,
        string? AllPagesOverlayFile,
        Overlay.Position Position,
        bool AdjustRotation,
        Dictionary<int, string> SpecificPageOverlayFile,
        string? Password,
        string? OwnerPassword);
}
