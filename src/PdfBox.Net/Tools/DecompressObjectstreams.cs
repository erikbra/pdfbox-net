/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: tools/src/main/java/org/apache/pdfbox/tools/DecompressObjectstreams.java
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

using PdfBox.Net.PDModel;

namespace PdfBox.Net.Tools;

public static class DecompressObjectstreams
{
    public static int Run(string[] args, TextWriter? error = null)
    {
        return WriteDecodedDoc.Run(args, error);
    }

    internal static int RunDecompressCommand(string[] args, TextWriter error)
    {
        string? input = null;
        string? output = null;
        string? password = null;
        try
        {
            for (int i = 0; i < args.Length; i++)
            {
                string option = args[i];
                switch (option)
                {
                    case "-i":
                    case "--input":
                        input = ToolSupport.ReadOptionValue(args, ref i, option);
                        break;
                    case "-o":
                    case "--output":
                        output = ToolSupport.ReadOptionValue(args, ref i, option);
                        break;
                    case "-password":
                        password = ToolSupport.ReadOptionValue(args, ref i, option);
                        break;
                    default:
                        throw new ArgumentException($"Unknown option: {option}");
                }
            }

            if (string.IsNullOrWhiteSpace(input))
            {
                throw new ArgumentException("Missing required option -i/--input.");
            }
            Rewrite(input, output ?? input, password);
            return 0;
        }
        catch (ArgumentException ex)
        {
            return ToolSupport.Usage(error, ex.Message);
        }
        catch (IOException ex)
        {
            return ToolSupport.IoError(error, "decompressing PDF document", ex);
        }
    }

    public static void Rewrite(string inputFile, string outputFile, string? password = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputFile);

        using PDDocument document = Loader.LoadPDF(inputFile, password);
        if (!OutputEncryption.IsOwner(document))
        {
            throw new ArgumentException("You are only allowed to decompress an encrypted document with the owner password.");
        }

        document.SetAllSecurityToBeRemoved(true);
        document.Save(outputFile);
    }
}
