/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 * Mechanically converted from Apache PDFBox Java source with AI assistance.
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/pdmodel/encryption/StandardSecurityHandler.java
 * PDFBOX_SOURCE_COMMIT: ccd281cfecedcc0ad39709bece5e67b19a54e8db
 * PORT_MODE: adapted
 * PORT_LAST_SYNC_COMMIT: 1a25632d28d3209f46660fc202f41938d359ab58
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

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using PdfBox.Net.COS;

namespace PdfBox.Net.PDModel.Encryption;

/// <summary>
/// The standard security handler. This security handler protects document with password.
/// </summary>
public sealed class StandardSecurityHandler : SecurityHandler<ProtectionPolicy>
{
    private static ILogger<StandardSecurityHandler> LOG => PdfBoxLogging.CreateLogger<StandardSecurityHandler>();

    private const int Revision2 = 2;
    private const int Revision3 = 3;
    private const int Revision4 = 4;
    private const int Revision5 = 5;
    private const int Revision6 = 6;

    /// <summary>Type of filter name as a string.</summary>
    public const string FILTER = "Standard";

    /// <summary>Protection policy class for this handler.</summary>
    public static readonly Type PROTECTION_POLICY_CLASS = typeof(StandardProtectionPolicy);

    /// <summary>
    /// Standard padding used during key derivation (PDF spec Algorithm 2, step a).
    /// </summary>
    internal static readonly byte[] EncryptPadding =
    {
        0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41,
        0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08,
        0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80,
        0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A
    };

    /// <summary>Constructs a new StandardSecurityHandler with no protection policy.</summary>
    public StandardSecurityHandler()
    {
    }

    /// <summary>Constructs a new StandardSecurityHandler for the given protection policy.</summary>
    /// <param name="standardProtectionPolicy">The protection policy to apply.</param>
    public StandardSecurityHandler(StandardProtectionPolicy standardProtectionPolicy)
        : base(standardProtectionPolicy)
    {
    }

    /// <inheritdoc/>
    public override void PrepareForDecryption(
        PDEncryption encryption,
        COSArray? documentIdArray,
        DecryptionMaterial decryptionMaterial)
    {
        if (decryptionMaterial is not StandardDecryptionMaterial standardDecryptionMaterial)
        {
            throw new IOException("StandardSecurityHandler requires a StandardDecryptionMaterial.");
        }

        string password = standardDecryptionMaterial.GetPassword() ?? string.Empty;

        int version = encryption.GetVersion();
        int revision = encryption.GetRevision();

        // Key length in bytes.
        int keyLengthBits = encryption.GetLength();
        int keyLengthBytes = version == 1 ? 5 : keyLengthBits / 8;
        if (keyLengthBytes < 5)
        {
            throw new IOException($"Invalid encryption dictionary length: {keyLengthBits}");
        }

        if (encryption.GetStdCryptFilterDictionary()?.GetCryptFilterMethod() is COSName cryptFilterMethod)
        {
            int expectedLength = cryptFilterMethod.GetName() switch
            {
                "AESV2" => 16,
                "AESV3" => 32,
                _ => 0,
            };
            if (expectedLength > 0 && keyLengthBytes < expectedLength)
            {
                LOG.LogWarning(
                    "Using {ActualLength} bytes key length instead of {ExpectedLength} in {EncryptionMethod} encryption?!",
                    keyLengthBytes, expectedLength, cryptFilterMethod.GetName());
            }
        }

        // For revision 5/6 the key is always 256-bit AES.
        if (revision == 5 || revision == 6)
        {
            PrepareForDecryptionRev56(encryption, password, revision);
            return;
        }

        // Revisions 2–4: Standard RC4 / AES-128.
        byte[] docId = GetFirstDocumentId(documentIdArray);
        bool encryptMetadata = encryption.IsEncryptMetaData();
        int permissions = encryption.GetPermissions();

        byte[] userKey = encryption.GetUserKey() ?? throw new IOException("/Encrypt/U entry is missing");
        byte[] ownerKey = encryption.GetOwnerKey() ?? throw new IOException("/Encrypt/O entry is missing");

        byte[] passwordBytes = GetPasswordBytes(password, revision);
        // A password that matches both entries authenticates as the owner.
        byte[] recoveredUserPassword = ComputeKeyFromOwnerPassword(passwordBytes, ownerKey, revision, keyLengthBytes);
        byte[] fileKey = ComputeEncryptionKey(recoveredUserPassword, ownerKey, permissions, docId,
            revision, keyLengthBytes, encryptMetadata);
        bool isOwnerPassword = IsUserPassword(fileKey, userKey, docId, revision);
        if (!isOwnerPassword)
        {
            fileKey = ComputeEncryptionKey(passwordBytes, ownerKey, permissions, docId,
                revision, keyLengthBytes, encryptMetadata);
            if (!IsUserPassword(fileKey, userKey, docId, revision))
            {
                throw new InvalidPasswordException("Cannot decrypt PDF, the password is incorrect.");
            }
        }

        if (revision == Revision4 && fileKey.Length < 16)
        {
            LOG.LogInformation("PDFBOX-5955: padding RC4 key to length 16");
            Array.Resize(ref fileKey, 16);
        }

        // Set up the security handler state.
        SetEncryptionKey(fileKey);
        SetKeyLength(keyLengthBytes * 8);

        // Determine whether AES is used (revision 4 with AES filter).
        bool useAes = false;
        if (revision == 4 || version == 4)
        {
            COSName? streamFilter = encryption.GetStreamFilterName();
            PDCryptFilterDictionary? stdCf = encryption.GetStdCryptFilterDictionary();
            if (stdCf?.GetCryptFilterMethod() is COSName cfm)
            {
                useAes = cfm.GetName() is "AESV2" or "AESV3";
            }

            SetStreamFilterName(streamFilter ?? COSName.IDENTITY);
            SetStringFilterName(encryption.GetStringFilterName() ?? COSName.IDENTITY);
        }

        SetAES(useAes);
        SetDecryptMetadata(encryptMetadata);

        SetAccessPermission(isOwnerPassword, permissions);

    }

    private static int ValidatePerms(
        PDEncryption encryption,
        int dictionaryPermissions,
        bool encryptMetadata,
        byte[] fileKey)
    {
        byte[]? encryptedPerms = encryption.GetPerms();
        if (encryptedPerms is null || encryptedPerms.Length < 16)
        {
            LOG.LogWarning("Verification of permissions failed (Perms missing or too short)");
            return 0;
        }

        byte[] perms = AesDecryptPermissions(fileKey, encryptedPerms[..16]);
        if (perms[9] != (byte)'a' || perms[10] != (byte)'d' || perms[11] != (byte)'b')
        {
            LOG.LogWarning("Verification of permissions failed (constant)");
            return 0;
        }

        int permsP = BinaryPrimitives.ReadInt32LittleEndian(perms);
        if (permsP != dictionaryPermissions)
        {
            LOG.LogWarning("Verification of permissions failed ({ActualPermissions} != {ExpectedPermissions})",
                permsP.ToString("X8"), dictionaryPermissions.ToString("X8"));
        }

        if (encryptMetadata && perms[8] != (byte)'T' || !encryptMetadata && perms[8] != (byte)'F')
        {
            LOG.LogWarning("Verification of permissions failed (EncryptMetadata)");
        }

        return permsP & dictionaryPermissions;
    }

    private static byte[] AesDecryptPermissions(byte[] key, byte[] data)
    {
        using Aes aes = Aes.Create();
        aes.Key = key;
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.None;
        using ICryptoTransform decryptor = aes.CreateDecryptor();
        return decryptor.TransformFinalBlock(data, 0, data.Length);
    }

    /// <inheritdoc/>
    public override void PrepareDocumentForEncryption(PDDocument doc)
    {
        ArgumentNullException.ThrowIfNull(doc);

        PDEncryption encryptionDictionary = doc.GetEncryption() ?? new PDEncryption();
        int version = ComputeVersionNumber();
        int revision = ComputeRevisionNumber(version);
        encryptionDictionary.SetFilter(FILTER);
        encryptionDictionary.SetVersion(version);
        if (version != Revision4 && version != Revision5)
        {
            encryptionDictionary.RemoveV45Filters();
        }

        encryptionDictionary.SetRevision(revision);
        encryptionDictionary.SetLength(GetKeyLength());

        if (GetProtectionPolicy() is not StandardProtectionPolicy protectionPolicy)
        {
            throw new IOException("StandardSecurityHandler requires a StandardProtectionPolicy.");
        }

        string ownerPassword = protectionPolicy.GetOwnerPassword() ?? string.Empty;
        string userPassword = protectionPolicy.GetUserPassword() ?? string.Empty;
        if (ownerPassword.Length == 0)
        {
            ownerPassword = userPassword;
        }

        int permissionInt = protectionPolicy.GetPermissions().GetPermissionBytes();
        encryptionDictionary.SetPermissions(permissionInt);

        int length = GetKeyLength() / 8;
        if (revision == Revision6)
        {
            ownerPassword = SaslPrep.SaslPrepStored(ownerPassword);
            userPassword = SaslPrep.SaslPrepStored(userPassword);
            PrepareEncryptionDictRev6(ownerPassword, userPassword, encryptionDictionary, permissionInt);
        }
        else
        {
            PrepareEncryptionDictRev234(ownerPassword, userPassword, encryptionDictionary, permissionInt, doc, revision, length);
        }

        doc.SetEncryptionDictionary(encryptionDictionary);
    }

    private int ComputeRevisionNumber(int version)
    {
        if (GetProtectionPolicy() is not StandardProtectionPolicy protectionPolicy)
        {
            throw new IOException("StandardSecurityHandler requires a StandardProtectionPolicy.");
        }

        AccessPermission permissions = protectionPolicy.GetPermissions();
        if (version < Revision2 && !permissions.HasAnyRevision3PermissionSet())
        {
            return Revision2;
        }

        if (version == Revision5)
        {
            return Revision6;
        }

        if (version == Revision4)
        {
            return Revision4;
        }

        if (version == Revision2 || version == Revision3 || permissions.HasAnyRevision3PermissionSet())
        {
            return Revision3;
        }

        return Revision4;
    }

    private void PrepareEncryptionDictRev234(
        string ownerPassword,
        string userPassword,
        PDEncryption encryptionDictionary,
        int permissionInt,
        PDDocument document,
        int revision,
        int length)
    {
        COSArray? idArray = document.GetDocument().GetDocumentID();
        byte[] userPasswordBytes = Encoding.Latin1.GetBytes(userPassword);
        byte[] ownerPasswordBytes = Encoding.Latin1.GetBytes(ownerPassword);

        if (idArray is null || idArray.Size() < 2)
        {
            using HashAlgorithm md5 = MessageDigests.GetMD5();
            IncrementalMd5Update(md5, BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
            IncrementalMd5Update(md5, ownerPasswordBytes);
            IncrementalMd5Update(md5, userPasswordBytes);
            IncrementalMd5Update(md5, Encoding.Latin1.GetBytes(document.GetDocument().ToString() ?? string.Empty));
            IncrementalMd5Update(md5, Encoding.Latin1.GetBytes(ToString() ?? string.Empty));
            byte[] id = FinalizeHash(md5);

            COSString idString = new(id);
            idArray = new COSArray();
            idArray.Add(idString);
            idArray.Add(idString);
            document.GetDocument().SetDocumentID(idArray);
        }

        if (idArray.Get(0) is not COSString idStringValue)
        {
            throw new IOException("Document ID must be a COSString.");
        }

        byte[] ownerBytes = ComputeOwnerPassword(ownerPasswordBytes, userPasswordBytes, revision, length);
        byte[] idBytes = idStringValue.GetBytes();
        byte[] userBytes = ComputeUserKeyForPassword(userPasswordBytes, ownerBytes, permissionInt, idBytes, revision, length, true);

        SetEncryptionKey(ComputeEncryptionKey(userPasswordBytes, ownerBytes, permissionInt, idBytes, revision, length, true));
        SetKeyLength(length * 8);
        SetDecryptMetadata(true);
        SetAES(false);

        encryptionDictionary.SetOwnerKey(ownerBytes);
        encryptionDictionary.SetUserKey(userBytes);

        if (revision == Revision4)
        {
            PrepareEncryptionDictAES(encryptionDictionary, COSName.GetPDFName("AESV2"));
        }
    }

    private void PrepareEncryptionDictRev6(
        string ownerPassword,
        string userPassword,
        PDEncryption encryptionDictionary,
        int permissionInt)
    {
        byte[] fileKey = new byte[32];
        RandomNumberGenerator.Fill(fileKey);
        SetEncryptionKey(fileKey);
        SetKeyLength(256);
        SetDecryptMetadata(true);

        byte[] userPasswordBytes = Truncate127(Encoding.UTF8.GetBytes(userPassword));
        byte[] userValidationSalt = new byte[8];
        byte[] userKeySalt = new byte[8];
        RandomNumberGenerator.Fill(userValidationSalt);
        RandomNumberGenerator.Fill(userKeySalt);
        byte[] hashU = ComputeHash2B(Concat(userPasswordBytes, userValidationSalt), userPasswordBytes, Array.Empty<byte>());
        byte[] u = Concat(hashU, userValidationSalt, userKeySalt);

        byte[] hashUE = ComputeHash2B(Concat(userPasswordBytes, userKeySalt), userPasswordBytes, Array.Empty<byte>());
        byte[] ue = AesEncrypt256NoPadding(hashUE, fileKey);

        byte[] ownerPasswordBytes = Truncate127(Encoding.UTF8.GetBytes(ownerPassword));
        byte[] ownerValidationSalt = new byte[8];
        byte[] ownerKeySalt = new byte[8];
        RandomNumberGenerator.Fill(ownerValidationSalt);
        RandomNumberGenerator.Fill(ownerKeySalt);
        byte[] hashO = ComputeHash2B(Concat(ownerPasswordBytes, ownerValidationSalt, u), ownerPasswordBytes, u);
        byte[] o = Concat(hashO, ownerValidationSalt, ownerKeySalt);

        byte[] hashOE = ComputeHash2B(Concat(ownerPasswordBytes, ownerKeySalt, u), ownerPasswordBytes, u);
        byte[] oe = AesEncrypt256NoPadding(hashOE, fileKey);

        encryptionDictionary.SetUserKey(u);
        encryptionDictionary.SetUserEncryptionKey(ue);
        encryptionDictionary.SetOwnerKey(o);
        encryptionDictionary.SetOwnerEncryptionKey(oe);

        PrepareEncryptionDictAES(encryptionDictionary, COSName.GetPDFName("AESV3"));

        byte[] perms = new byte[16];
        perms[0] = (byte)permissionInt;
        perms[1] = (byte)(permissionInt >> 8);
        perms[2] = (byte)(permissionInt >> 16);
        perms[3] = (byte)(permissionInt >> 24);
        perms[4] = 0xFF;
        perms[5] = 0xFF;
        perms[6] = 0xFF;
        perms[7] = 0xFF;
        perms[8] = (byte)'T';
        perms[9] = (byte)'a';
        perms[10] = (byte)'d';
        perms[11] = (byte)'b';
        RandomNumberGenerator.Fill(perms.AsSpan(12, 4));

        encryptionDictionary.SetPerms(AesEncrypt256NoPadding(fileKey, perms));
    }

    private void PrepareEncryptionDictAES(PDEncryption encryptionDictionary, COSName aesVName)
    {
        PDCryptFilterDictionary cryptFilterDictionary = new();
        cryptFilterDictionary.SetCryptFilterMethod(aesVName);
        cryptFilterDictionary.SetLength(GetKeyLength());
        encryptionDictionary.SetStdCryptFilterDictionary(cryptFilterDictionary);
        encryptionDictionary.SetStreamFilterName(COSName.GetPDFName("StdCF"));
        encryptionDictionary.SetStringFilterName(COSName.GetPDFName("StdCF"));
        SetStreamFilterName(COSName.GetPDFName("StdCF"));
        SetStringFilterName(COSName.GetPDFName("StdCF"));
        SetAES(true);
    }

    // -----------------------------------------------------------------------
    // Revision 5 / 6 (AES-256)
    // -----------------------------------------------------------------------

    private void PrepareForDecryptionRev56(PDEncryption encryption, string password, int revision)
    {
        byte[] passwordBytes = GetPasswordBytes(password, revision);

        byte[] userKey = encryption.GetUserKey() ?? throw new IOException("/Encrypt/U entry is missing");
        byte[] ownerKey = encryption.GetOwnerKey() ?? throw new IOException("/Encrypt/O entry is missing");
        byte[]? oeKey = encryption.GetOwnerEncryptionKey();
        byte[]? ueKey = encryption.GetUserEncryptionKey();

        if (oeKey is null || ueKey is null)
        {
            throw new IOException("Encryption dictionary is missing required rev-5/6 entries.");
        }

        if (userKey.Length < 48 || ownerKey.Length < 48)
        {
            throw new IOException("Encryption dictionary contains an incomplete user or owner key.");
        }

        byte[] fileKey;
        byte[] userEntry = userKey[..48];
        byte[] ownerHash = ComputeRev56Hash(passwordBytes, ownerKey[32..40], userEntry, revision);
        bool isOwner = ConstantTimeEquals(ownerHash, ownerKey[..32]);
        if (isOwner)
        {
            byte[] ownerKeyHash = ComputeRev56Hash(passwordBytes, ownerKey[40..48], userEntry, revision);
            fileKey = AesDecrypt256(ownerKeyHash, oeKey);
        }
        else
        {
            byte[] userHash = ComputeRev56Hash(passwordBytes, userKey[32..40], [], revision);
            if (!ConstantTimeEquals(userHash, userKey[..32]))
            {
                throw new InvalidPasswordException("Cannot decrypt PDF, the password is incorrect.");
            }

            byte[] userKeyHash = ComputeRev56Hash(passwordBytes, userKey[40..48], [], revision);
            fileKey = AesDecrypt256(userKeyHash, ueKey);
        }

        SetEncryptionKey(fileKey);
        SetKeyLength(256);
        SetAES(true);
        SetDecryptMetadata(encryption.IsEncryptMetaData());

        int permissions = ValidatePerms(encryption, encryption.GetPermissions(), encryption.IsEncryptMetaData(), fileKey);
        SetAccessPermission(isOwner, permissions);
    }

    private void SetAccessPermission(bool isOwner, int permissions)
    {
        AccessPermission access = isOwner ? AccessPermission.GetOwnerAccessPermission() : new AccessPermission(permissions);
        if (!isOwner)
        {
            access.SetReadOnly();
        }

        SetCurrentAccessPermission(access);
    }

    // -----------------------------------------------------------------------
    // Revision 2–4 key derivation helpers  (PDF spec section 7.6.3)
    // -----------------------------------------------------------------------

    /// <summary>
    /// Computes the file encryption key (PDF spec Algorithm 2).
    /// </summary>
    internal static byte[] ComputeEncryptionKey(
        byte[] password,
        byte[] ownerKey,
        int permissions,
        byte[] docId,
        int revision,
        int keyLengthBytes,
        bool encryptMetadata)
    {
        using HashAlgorithm md5 = MessageDigests.GetMD5();
        IncrementalMd5Update(md5, PadOrTruncatePassword(password));
        IncrementalMd5Update(md5, ownerKey);

        // Permissions as 4 bytes, little-endian.
        IncrementalMd5Update(md5, new byte[]
        {
            (byte)(permissions & 0xFF),
            (byte)((permissions >> 8) & 0xFF),
            (byte)((permissions >> 16) & 0xFF),
            (byte)((permissions >> 24) & 0xFF)
        });
        IncrementalMd5Update(md5, docId);

        if (revision == 4 && !encryptMetadata)
        {
            IncrementalMd5Update(md5, new byte[] { 0xFF, 0xFF, 0xFF, 0xFF });
        }

        byte[] digest = FinalizeHash(md5);

        if (revision >= 3)
        {
            // 50 additional MD5 rounds on first keyLengthBytes bytes.
            for (int i = 0; i < 50; i++)
            {
                digest = MD5.HashData(digest.AsSpan(0, keyLengthBytes));
            }
        }

        byte[] result = new byte[keyLengthBytes];
        Array.Copy(digest, result, keyLengthBytes);
        return result;
    }

    /// <summary>
    /// Checks whether <paramref name="password"/> authenticates as the user password.
    /// </summary>
    internal static bool IsUserPassword(
        byte[] fileKey,
        byte[] storedUserKey,
        byte[] docId,
        int revision)
    {
        byte[] computed = ComputeUserKey(fileKey, docId, revision);

        if (revision < 3)
        {
            // All 32 bytes must match.
            return ConstantTimeEquals(computed, storedUserKey);
        }

        // Rev 3+: first 16 bytes only.
        return ConstantTimeEquals(computed.AsSpan(0, 16), storedUserKey.AsSpan(0, 16));
    }

    /// <summary>
    /// Derives the RC4 key from the owner password, then uses it to decrypt /O and recover the
    /// padded user password bytes used to derive the file key.
    /// </summary>
    internal static byte[] ComputeKeyFromOwnerPassword(
        byte[] ownerPassword,
        byte[] ownerKey,
        int revision,
        int keyLengthBytes)
    {
        // Step 1: MD5 of padded owner password.
        byte[] padded = PadOrTruncatePassword(ownerPassword);
        byte[] digest = MD5.HashData(padded);

        if (revision >= 3)
        {
            for (int i = 0; i < 50; i++)
            {
                digest = MD5.HashData(digest.AsSpan(0, keyLengthBytes));
            }
        }

        byte[] rc4Key = new byte[keyLengthBytes];
        Array.Copy(digest, rc4Key, keyLengthBytes);

        // Step 2: RC4-decrypt /O to recover padded user password.
        byte[] userPadded;
        if (revision < 3)
        {
            userPadded = RC4Apply(rc4Key, ownerKey);
        }
        else
        {
            // 20 rounds: start at 19, XOR key bytes with round number, then decrypt.
            userPadded = (byte[])ownerKey.Clone();
            byte[] roundKey = new byte[keyLengthBytes];
            for (int i = 19; i >= 0; i--)
            {
                for (int j = 0; j < keyLengthBytes; j++)
                {
                    roundKey[j] = (byte)(rc4Key[j] ^ i);
                }

                userPadded = RC4Apply(roundKey, userPadded);
            }
        }

        return userPadded;
    }

    // -----------------------------------------------------------------------
    // User key computation (PDF spec Algorithm 4 / 5)
    // -----------------------------------------------------------------------

    private static byte[] ComputeUserKey(byte[] fileKey, byte[] docId, int revision)
    {
        if (revision < 3)
        {
            // Algorithm 4: RC4 of the padding constant.
            return RC4Apply(fileKey, EncryptPadding);
        }

        // Algorithm 5: MD5(padding + docId), then RC4-encrypt 20 times.
        using HashAlgorithm md5 = MessageDigests.GetMD5();
        IncrementalMd5Update(md5, EncryptPadding);
        IncrementalMd5Update(md5, docId);
        byte[] digest = FinalizeHash(md5);

        int keyLen = fileKey.Length;
        byte[] result = digest;
        byte[] roundKey = new byte[keyLen];

        for (int i = 0; i < 20; i++)
        {
            for (int j = 0; j < keyLen; j++)
            {
                roundKey[j] = (byte)(fileKey[j] ^ i);
            }

            result = RC4Apply(roundKey, result);
        }

        byte[] finalResult = new byte[32];
        Array.Copy(result, finalResult, result.Length);
        return finalResult;
    }

    private static byte[] ComputeUserKeyForPassword(
        byte[] password,
        byte[] owner,
        int permissions,
        byte[] id,
        int revision,
        int keyLengthBytes,
        bool encryptMetadata)
    {
        byte[] encKey = ComputeEncryptionKey(password, owner, permissions, id, revision, keyLengthBytes, encryptMetadata);
        return ComputeUserKey(encKey, id, revision);
    }

    private static byte[] ComputeOwnerPassword(
        byte[] ownerPassword,
        byte[] userPassword,
        int revision,
        int keyLengthBytes)
    {
        if (revision == Revision2 && keyLengthBytes != 5)
        {
            throw new IOException($"Expected length=5 actual={keyLengthBytes}");
        }

        byte[] rc4Key = ComputeRC4Key(ownerPassword, revision, keyLengthBytes);
        byte[] encrypted = RC4Apply(rc4Key, PadOrTruncatePassword(userPassword));

        if (revision is Revision3 or Revision4)
        {
            byte[] iterationKey = new byte[rc4Key.Length];
            for (int i = 1; i < 20; i++)
            {
                Array.Copy(rc4Key, iterationKey, rc4Key.Length);
                for (int j = 0; j < iterationKey.Length; j++)
                {
                    iterationKey[j] = (byte)(iterationKey[j] ^ i);
                }

                encrypted = RC4Apply(iterationKey, encrypted);
            }
        }

        return encrypted;
    }

    private static byte[] ComputeRC4Key(byte[] ownerPassword, int revision, int keyLengthBytes)
    {
        byte[] digest = MD5.HashData(PadOrTruncatePassword(ownerPassword));
        if (revision is Revision3 or Revision4)
        {
            for (int i = 0; i < 50; i++)
            {
                digest = MD5.HashData(digest.AsSpan(0, keyLengthBytes));
            }
        }

        byte[] rc4Key = new byte[keyLengthBytes];
        Array.Copy(digest, rc4Key, keyLengthBytes);
        return rc4Key;
    }

    // -----------------------------------------------------------------------
    // Utility helpers
    // -----------------------------------------------------------------------

    private static byte[] PadOrTruncatePassword(byte[] password)
    {
        byte[] result = new byte[32];
        int copyLen = Math.Min(password.Length, 32);
        Array.Copy(password, result, copyLen);
        if (copyLen < 32)
        {
            Array.Copy(EncryptPadding, 0, result, copyLen, 32 - copyLen);
        }

        return result;
    }

    private static byte[] GetPasswordBytes(string password, int revision = Revision4)
    {
        return revision switch
        {
            Revision5 => Encoding.UTF8.GetBytes(password),
            Revision6 => Encoding.UTF8.GetBytes(SaslPrep.SaslPrepQuery(password)),
            _ => Encoding.Latin1.GetBytes(password)
        };
    }

    private static byte[] GetFirstDocumentId(COSArray? documentIdArray)
    {
        if (documentIdArray is not null && documentIdArray.Size() > 0)
        {
            COSBase? item = documentIdArray.GetObject(0);
            if (item is COSString cosStr)
            {
                return cosStr.GetBytes();
            }
        }

        return Array.Empty<byte>();
    }

    private static byte[] RC4Apply(byte[] key, byte[] data)
    {
        RC4Cipher rc4 = new();
        rc4.SetKey(key);
        using MemoryStream output = new(data.Length);
        rc4.Write(data, output);
        return output.ToArray();
    }

    private static bool ConstantTimeEquals(byte[] a, byte[] b)
    {
        return ConstantTimeEquals(a.AsSpan(), b.AsSpan());
    }

    private static bool ConstantTimeEquals(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        int diff = 0;
        for (int i = 0; i < a.Length; i++)
        {
            diff |= a[i] ^ b[i];
        }

        return diff == 0;
    }

    // -----------------------------------------------------------------------
    // Revision 5/6 helpers
    // -----------------------------------------------------------------------

    private static byte[] ComputeRev56Hash(byte[] password, byte[] salt, byte[] userKey, int revision)
    {
        byte[] truncatedPassword = Truncate127(password);
        byte[] adjustedUserKey = AdjustUserKey(userKey);
        byte[] input = Concat(truncatedPassword, salt, adjustedUserKey);
        return revision == Revision5
            ? SHA256.HashData(input)
            : ComputeHash2B(input, truncatedPassword, adjustedUserKey);
    }

    private static byte[] AesDecrypt256(byte[] key, byte[] data)
    {
        // Decrypt with AES-256 CBC, zero IV (per PDF spec).
        using Aes aes = Aes.Create();
        aes.Key = key;
        aes.IV = new byte[16];
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;
        using ICryptoTransform decryptor = aes.CreateDecryptor();
        return decryptor.TransformFinalBlock(data, 0, data.Length);
    }

    private static byte[] AesEncrypt256NoPadding(byte[] key, byte[] data)
    {
        using Aes aes = Aes.Create();
        aes.Key = key;
        aes.IV = new byte[16];
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.None;
        using ICryptoTransform encryptor = aes.CreateEncryptor();
        return encryptor.TransformFinalBlock(data, 0, data.Length);
    }

    private static byte[] ComputeHash2B(byte[] input, byte[] password, byte[] userKey)
    {
        byte[] k = SHA256.HashData(input);
        byte[] e = Array.Empty<byte>();

        for (int round = 0; round < 64 || (e[^1] & 0xFF) > round - 32; round++)
        {
            bool includeUserKey = userKey.Length >= 48;
            byte[] k1 = new byte[64 * (password.Length + k.Length + (includeUserKey ? 48 : 0))];
            int pos = 0;
            for (int i = 0; i < 64; i++)
            {
                Array.Copy(password, 0, k1, pos, password.Length);
                pos += password.Length;
                Array.Copy(k, 0, k1, pos, k.Length);
                pos += k.Length;
                if (includeUserKey)
                {
                    Array.Copy(userKey, 0, k1, pos, 48);
                    pos += 48;
                }
            }

            byte[] key = k[..16];
            byte[] iv = k[16..32];
            using Aes aes = Aes.Create();
            aes.Key = key;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.None;
            using ICryptoTransform encryptor = aes.CreateEncryptor();
            e = encryptor.TransformFinalBlock(k1, 0, k1.Length);

            int remainder = Mod3(e.AsSpan(0, 16));
            k = remainder switch
            {
                0 => SHA256.HashData(e),
                1 => SHA384.HashData(e),
                _ => SHA512.HashData(e)
            };
        }

        if (k.Length <= 32)
        {
            return k;
        }

        byte[] truncated = new byte[32];
        Array.Copy(k, truncated, 32);
        return truncated;
    }

    private static int Mod3(ReadOnlySpan<byte> bigEndianBytes)
    {
        int remainder = 0;
        foreach (byte b in bigEndianBytes)
        {
            remainder = ((remainder << 8) + b) % 3;
        }

        return remainder;
    }

    private static byte[] AdjustUserKey(byte[] userKey)
    {
        if (userKey.Length == 0)
        {
            return Array.Empty<byte>();
        }

        if (userKey.Length < 48)
        {
            throw new IOException("Bad U length");
        }

        if (userKey.Length == 48)
        {
            return userKey;
        }

        byte[] adjusted = new byte[48];
        Array.Copy(userKey, adjusted, 48);
        return adjusted;
    }

    private static byte[] Concat(byte[] a, byte[] b)
    {
        byte[] result = new byte[a.Length + b.Length];
        Array.Copy(a, 0, result, 0, a.Length);
        Array.Copy(b, 0, result, a.Length, b.Length);
        return result;
    }

    private static byte[] Concat(byte[] a, byte[] b, byte[] c)
    {
        byte[] result = new byte[a.Length + b.Length + c.Length];
        Array.Copy(a, 0, result, 0, a.Length);
        Array.Copy(b, 0, result, a.Length, b.Length);
        Array.Copy(c, 0, result, a.Length + b.Length, c.Length);
        return result;
    }

    private static byte[] Truncate127(byte[] input)
    {
        if (input.Length <= 127)
        {
            return input;
        }

        byte[] truncated = new byte[127];
        Array.Copy(input, truncated, 127);
        return truncated;
    }

    // -----------------------------------------------------------------------
    // HashAlgorithm incremental helpers (BCL API does not expose Add/Update directly)
    // -----------------------------------------------------------------------

    private static void IncrementalMd5Update(HashAlgorithm algorithm, byte[] data)
    {
        algorithm.TransformBlock(data, 0, data.Length, null, 0);
    }

    private static byte[] FinalizeHash(HashAlgorithm algorithm)
    {
        algorithm.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return algorithm.Hash!;
    }
}
