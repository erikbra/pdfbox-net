using System.Text;
using PdfBox.Net.IO;

namespace PdfBox.Net.PdfParser;

/// <summary>Byte access for the parser's tokenization and recovery scans.</summary>
internal sealed class PDFSource
{
    private const int PageSize = 4096;
    private readonly byte[]? _bytes;
    private readonly RandomAccessRead? _source;
    private readonly byte[]? _page;
    private readonly CancellationToken _cancellationToken;
    private long _pageStart = -1;

    internal PDFSource(byte[] bytes)
    {
        _bytes = bytes;
        Length = bytes.LongLength;
    }

    internal PDFSource(RandomAccessRead source, CancellationToken cancellationToken)
    {
        _source = source;
        _cancellationToken = cancellationToken;
        Length = source.Length();
        _page = new byte[PageSize];
    }

    internal long Length { get; }
    internal bool UsesSourceViews => _source is not null;

    internal byte this[long position]
    {
        get
        {
            if (_bytes is not null)
            {
                return _bytes[position];
            }

            long pageStart = position - position % PageSize;
            if (pageStart != _pageStart)
            {
                FillPage(pageStart);
            }

            return _page![position - pageStart];
        }
    }

    private void FillPage(long start)
    {
        _pageStart = -1;
        try
        {
            ThrowIfCancellationRequested();
            _source!.Seek(start);

            int count = (int)Math.Min(PageSize, Length - start);
            int available = 0;
            while (available < count)
            {
                ThrowIfCancellationRequested();
                int read = _source.Read(_page!, available, count - available);
                ThrowIfCancellationRequested();
                if (read <= 0)
                {
                    throw new EndOfStreamException("Unexpected end of the PDF source.");
                }

                available += read;
            }

            _pageStart = start;
        }
        catch (IOException exception)
        {
            throw new PDFSourceReadException("Could not read PDF source syntax.", exception);
        }
    }

    internal void ThrowIfCancellationRequested() => _cancellationToken.ThrowIfCancellationRequested();

    internal string GetAsciiString(long start, long length)
    {
        if (_bytes is not null)
        {
            return Encoding.ASCII.GetString(_bytes, checked((int)start), checked((int)length));
        }

        byte[] token = new byte[checked((int)length)];
        for (int i = 0; i < token.Length; i++)
        {
            token[i] = this[start + i];
        }

        return Encoding.ASCII.GetString(token);
    }

    internal long IndexOf(byte[] pattern, long start, long endExclusive)
    {
        for (long i = start; i <= endExclusive - pattern.Length; i++)
        {
            if (Matches(i, pattern))
            {
                return i;
            }
        }

        return -1;
    }

    internal bool Matches(long start, byte[] pattern)
    {
        if (start < 0 || start > Length - pattern.Length)
        {
            return false;
        }

        for (int i = 0; i < pattern.Length; i++)
        {
            if (this[start + i] != pattern[i])
            {
                return false;
            }
        }

        return true;
    }

    internal RandomAccessReadView? CreateView(long start, long length)
    {
        ThrowIfCancellationRequested();
        try
        {
            return _source?.CreateView(start, length);
        }
        catch (IOException exception)
        {
            throw new PDFSourceReadException("Could not create a view of the PDF source.", exception);
        }
    }

    // Used by the existing buffered load paths, which give each stream its own copy.
    internal byte[] CopyBufferedRange(long start, long length) =>
        _bytes!.AsSpan(checked((int)start), checked((int)length)).ToArray();
}

// Keep source I/O failures out of the parser's malformed-PDF recovery.
internal sealed class PDFSourceReadException(string message, IOException innerException)
    : IOException(message, innerException);
