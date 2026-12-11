/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Adapted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: tools/src/main/java/org/apache/pdfbox/tools/OutputEncryption.java
 * PDFBOX_SOURCE_COMMIT: afe361414aa555337e1910df24c08d56227ff1fc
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
using System.Security.Cryptography;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Encryption;

namespace PdfBox.Net.Tools;

/// <summary>
/// Preserves encryption and the permissions shared by all encrypted inputs when a tool writes a PDF.
/// </summary>
internal sealed class OutputEncryption(string? password, string? ownerPassword)
{
    private readonly string _password = password ?? string.Empty;
    private readonly string? _ownerPassword = ownerPassword;
    private AccessPermission? _permission;
    private bool _openedAsOwner = true;
    private bool _noteWritten;

    public static bool IsOwner(PDDocument document)
    {
        if (!document.IsEncrypted())
        {
            return true;
        }

        AccessPermission permission = document.GetCurrentAccessPermission();
        // A loaded .NET encryption dictionary does not retain the parser's handler.
        // The Standard filter marks permissions read-only when opened as a user.
        string filter = document.GetEncryption()!.GetFilter() ?? PDEncryption.DEFAULT_NAME;
        return string.Equals(filter, PDEncryption.DEFAULT_NAME, StringComparison.Ordinal)
            ? !permission.IsReadOnly()
            : permission.IsOwnerPermission();
    }

    public void AddInput(PDDocument document)
    {
        if (!document.IsEncrypted())
        {
            return;
        }

        int permissionBytes = document.GetEncryption()!.GetPermissions();
        _permission = new AccessPermission((_permission?.GetPermissionBytes() ?? -1) & permissionBytes);
        _openedAsOwner &= IsOwner(document);
    }

    public void Apply(PDDocument output, TextWriter messages)
    {
        if (_permission is null)
        {
            if (output.IsEncrypted())
            {
                output.SetAllSecurityToBeRemoved(true);
            }
            return;
        }

        string owner;
        string user;
        if (_ownerPassword is not null)
        {
            owner = _ownerPassword;
            user = _password;
        }
        else if (_openedAsOwner)
        {
            owner = _password;
            user = string.Empty;
            WriteNote(messages, "Note: the output is encrypted with the given password as owner password and without user password.");
        }
        else
        {
            owner = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
            user = _password;
            WriteNote(messages, "Note: the output is encrypted with a random owner password. Use -ownerPassword to keep the owner password of the input.");
        }

        StandardProtectionPolicy policy = new(owner, user, new AccessPermission(_permission.GetPermissionBytes()));
        policy.SetEncryptionKeyLength(256);
        output.Protect(policy);
    }

    private void WriteNote(TextWriter messages, string note)
    {
        if (!_noteWritten)
        {
            messages.WriteLine(note);
            _noteWritten = true;
        }
    }
}
