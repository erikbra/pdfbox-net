/*
 * Copyright (c) 2026 Erik A. Brandstadmoen (C# port modifications/adaptations).
 *
 * PDFBOX_SOURCE_PATH: pdfbox/src/main/java/org/apache/pdfbox/filter/ASCII85InputStream.java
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

namespace PdfBox.Net.Filter;

public sealed class ASCII85InputStream : Stream
{
    private const byte Terminator = (byte)'~';
    private const byte Offset = (byte)'!';
    private const byte Newline = (byte)'\n';
    private const byte Return = (byte)'\r';
    private const byte Space = (byte)' ';
    private const byte PaddingU = (byte)'u';
    private const byte Z = (byte)'z';

    private readonly Stream _input;
    private int _index;
    private int _count;
    private bool _eof;
    private byte[]? _ascii = new byte[5];
    private byte[]? _decoded = new byte[4];

    public ASCII85InputStream(Stream input)
    {
        _input = input ?? throw new ArgumentNullException(nameof(input));
    }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int ReadByte()
    {
        if (_index >= _count)
        {
            if (_eof)
            {
                return -1;
            }

            _index = 0;
            byte z;
            do
            {
                int next = _input.ReadByte();
                if (next == -1)
                {
                    _count = 0;
                    _eof = true;
                    return -1;
                }

                z = (byte)next;
            } while (IsWhitespace(z));

            if (z == Terminator)
            {
                _eof = true;
                _ascii = null;
                _decoded = null;
                _count = 0;
                return -1;
            }

            if (z == Z)
            {
                _decoded![0] = _decoded[1] = _decoded[2] = _decoded[3] = 0;
                _count = 4;
            }
            else
            {
                _ascii![0] = z;
                int k;
                for (k = 1; k < 5; ++k)
                {
                    do
                    {
                        int next = _input.ReadByte();
                        // A missing end-of-data marker ends the last group like ~>.
                        z = next == -1 ? Terminator : (byte)next;
                    } while (IsWhitespace(z));

                    _ascii[k] = z;
                    if (z == Terminator)
                    {
                        _ascii[k] = PaddingU;
                        break;
                    }
                }

                _count = k - 1;
                if (_count == 0)
                {
                    _eof = true;
                    _ascii = null;
                    _decoded = null;
                    return -1;
                }

                if (k < 5)
                {
                    for (++k; k < 5; ++k)
                    {
                        _ascii[k] = PaddingU;
                    }

                    _eof = true;
                }

                long value = 0;
                for (k = 0; k < 5; ++k)
                {
                    int adjusted = _ascii[k] - Offset;
                    if (adjusted < 0 || adjusted > 93)
                    {
                        _count = 0;
                        _eof = true;
                        _ascii = null;
                        _decoded = null;
                        throw new IOException("Invalid data in Ascii85 stream");
                    }

                    value = (value * 85L) + adjusted;
                }

                for (k = 3; k >= 0; --k)
                {
                    _decoded![k] = (byte)(value & 0xFF);
                    value >>= 8;
                }
            }
        }

        return _decoded![_index++] & 0xFF;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        if (offset + count > buffer.Length)
        {
            throw new ArgumentException("Offset and count exceed buffer length.");
        }

        if (_eof && _index >= _count)
        {
            return 0;
        }

        int read = 0;
        for (; read < count; read++)
        {
            if (_index < _count)
            {
                buffer[offset + read] = _decoded![_index++];
                continue;
            }

            int next = ReadByte();
            if (next == -1)
            {
                break;
            }

            buffer[offset + read] = (byte)next;
        }

        return read;
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    // PDF white-space characters: NUL, HT, LF, FF, CR and SP.
    private static bool IsWhitespace(byte value)
    {
        return value is 0 or (byte)'\t' or Newline or (byte)'\f' or Return or Space;
    }

    protected override void Dispose(bool disposing)
    {
        _count = 0;
        _ascii = null;
        _decoded = null;
        _eof = true;
        if (disposing)
        {
            _input.Dispose();
        }

        base.Dispose(disposing);
    }
}
