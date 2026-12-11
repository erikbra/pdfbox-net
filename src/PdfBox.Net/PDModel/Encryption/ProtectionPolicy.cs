/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/encryption/ProtectionPolicy.java
 * PDFBOX_SOURCE_COMMIT: ccd281cfecedcc0ad39709bece5e67b19a54e8db
 * PORT_MODE: mechanical
 * PORT_LAST_SYNC_COMMIT: facfdc392c3da773eccd878bcd23128d826bf9cb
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

namespace PdfBox.Net.PDModel.Encryption;

public abstract partial class ProtectionPolicy
{
    private const short DefaultKeyLength = 256;

    private short _encryptionKeyLength = DefaultKeyLength;
    private bool _preferAes;

    /// <summary>
    /// Sets the encryption key length. The default is 256-bit AES. A 40- or 128-bit key
    /// remains available for compatibility with older PDF readers.
    /// </summary>
    public void SetEncryptionKeyLength(int keyLength)
    {
        if (keyLength != 40 && keyLength != 128 && keyLength != 256)
        {
            throw new ArgumentException($"Invalid key length '{keyLength}' value must be 40, 128 or 256!", nameof(keyLength));
        }

        _encryptionKeyLength = (short)keyLength;
    }

    public int GetEncryptionKeyLength()
    {
        return _encryptionKeyLength;
    }

    public bool IsPreferAes()
    {
        return _preferAes;
    }

    public void SetPreferAes(bool preferAes)
    {
        _preferAes = preferAes;
    }
}
