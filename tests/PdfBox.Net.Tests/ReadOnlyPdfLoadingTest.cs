using System.Text;
using Microsoft.Extensions.Logging;
using PdfBox.Net.COS;
using PdfBox.Net.ContentStream;
using PdfBox.Net.IO;
using PdfBox.Net.Logging;
using PdfBox.Net.PDModel;
using PdfBox.Net.PDModel.Encryption;

namespace PdfBox.Net.Tests;

[CollectionDefinition("PDF parser logging", DisableParallelization = true)]
public sealed class PdfParserLoggingCollection;

[Collection("PDF parser logging")]
public sealed class ReadOnlyPdfLoadingTest
{
    [Theory]
    [InlineData("classic-xref-fixture.pdf", 1, "Classic Fixture", false)]
    [InlineData("flate-content-fixture.pdf", 1, "Classic Fixture", false)]
    [InlineData("xref-stream-fixture.pdf", 1, "XRef Stream Fixture", false)]
    [InlineData("xref-stream-object-stream-fixture.pdf", 1, "XRef Stream + ObjStm Fixture", false)]
    [InlineData("rotation.pdf", 2, "Microsoft Word - Document1", true)]
    public void LoadPDFReadOnlyReadsPageTreesAndContents(string fixture, int pages, string? title, bool linearized)
    {
        byte[] bytes = ReadFixture(fixture);
        using PDDocument buffered = Loader.LoadPDF(bytes);
        TrackingSource source = new(bytes, maxReadSize: 37);
        using PDDocument document = Loader.LoadPDFReadOnly(source, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(pages, document.GetNumberOfPages());
        Assert.Equal(title, document.GetDocumentInformation().GetTitle());
        Assert.Equal(linearized, document.GetDocument().GetLinearizedDictionary() is not null);
        for (int i = 0; i < pages; i++)
        {
            using Stream? actual = ((PDContentStream)document.GetPage(i)).GetContents();
            using Stream? expected = ((PDContentStream)buffered.GetPage(i)).GetContents();
            Assert.Equal(ReadBytes(expected), ReadBytes(actual));
        }
    }

    [Theory]
    [InlineData(24 * 1024 * 1024L, false)]
    [InlineData(24 * 1024 * 1024L, true)]
    [InlineData((long)int.MaxValue + 4096, true)]
    public void LoadPDFReadOnlySkipsLargeRawPayloadUntilTheConsumerReadsIt(long payloadLength, bool indirectLength)
    {
        var (source, payloadStart) = BuildPdf(payloadLength, indirectLength);
        using CancellationTokenSource cancellation = new();
        using PDDocument document = Loader.LoadPDFReadOnly(source, cancellationToken: cancellation.Token);

        Assert.Equal(1, document.GetNumberOfPages());
        Assert.Equal(0, source.CloseCount);
        Assert.InRange(source.BytesRead, 1, 32 * 1024);
        Assert.InRange(source.MaxReadRequest, 1, 8 * 1024);
        Assert.Equal(0, source.BytesReadInRange(payloadStart + 8192, payloadStart + payloadLength - 8192));

        int readCount = source.Reads.Count;
        Assert.Single(source.Views);
        COSStream contents = Assert.IsType<COSStream>(document.GetPage(0).GetContents());
        using Stream first = contents.CreateRawInputStream();
        using Stream second = contents.CreateRawInputStream();
        Assert.Equal(payloadLength, first.Length);
        Assert.Equal(readCount, source.Reads.Count);

        // Cancellation applies to loading. The returned document still owns a usable source.
        cancellation.Cancel();
        first.Position = payloadLength / 2;
        second.Position = payloadLength - 2;
        Assert.Equal((int)'x', first.ReadByte());
        Assert.Equal((int)'x', second.ReadByte());
        Assert.Equal((int)'x', first.ReadByte());
        Assert.Equal(new long[] { payloadStart + payloadLength / 2, payloadStart + payloadLength - 2,
            payloadStart + payloadLength / 2 + 1 }, source.Reads.Skip(readCount).Select(read => read.Start));
        Assert.Equal(0, source.CloseCount);

        first.Dispose();
        second.Dispose();
        document.Dispose();
        document.Dispose();
        AssertSourceClosed(source);
    }

    [Fact]
    public void LoadPDFReadOnlyUsesTheDocumentScratchCacheForFilteredStreams()
    {
        TrackingSource source = new(ReadFixture("flate-content-fixture.pdf"));
        TrackingCache cache = new();
        int factoryCalls = 0;
        using PDDocument document = Loader.LoadPDFReadOnly(source, streamCacheCreateFunction: () =>
        {
            factoryCalls++;
            return cache;
        }, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1, factoryCalls);
        Assert.Equal(0, cache.BuffersCreated);
        using (Stream? stream = ((PDContentStream)document.GetPage(0)).GetContents())
        {
            Assert.NotEmpty(ReadBytes(stream));
            Assert.True(cache.BuffersCreated > 0);
        }

        int decodedBuffers = cache.BuffersCreated;
        using (var reader = document.GetPage(0).GetContentsForStreamParsing()!)
        {
            Assert.True(reader.Length() > 0);
            Assert.InRange(reader.Read(), 0, byte.MaxValue);
            Assert.True(cache.BuffersCreated > decodedBuffers);
        }

        document.Dispose();
        Assert.Equal(1, cache.CloseCount);
        AssertSourceClosed(source);
    }

    [Fact]
    public void LoadPDFReadOnlyRejectsSavingBeforeTouchingTheOutput()
    {
        TrackingSource source = new(ReadFixture("classic-xref-fixture.pdf"));
        using PDDocument document = Loader.LoadPDFReadOnly(source, cancellationToken: TestContext.Current.CancellationToken);
        using MemoryStream output = new();

        Assert.Throws<InvalidOperationException>(() => document.Save(output));
        Assert.Throws<InvalidOperationException>(() => document.SaveIncremental(output));
        Assert.Throws<InvalidOperationException>(() => document.SaveIncrementalForExternalSigning(output));
        Assert.Throws<InvalidOperationException>(() => document.Save(Path.Combine(
            Path.GetTempPath(), Guid.NewGuid().ToString(), "output.pdf")));
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public void LoadPDFReadOnlyKeepsStreamLengthRecoveryAndItsDiagnostic()
    {
        var (source, _) = BuildPdf(6000, declaredLength: 1);
        ILoggerFactory previous = PdfBoxLogging.LoggerFactory;
        using RecordingLogger logger = new();
        PdfBoxLogging.LoggerFactory = logger;
        try
        {
            using PDDocument document = Loader.LoadPDFReadOnly(source, cancellationToken: TestContext.Current.CancellationToken);
            using Stream? contents = ((PDContentStream)document.GetPage(0)).GetContents();
            byte[] bytes = ReadBytes(contents);
            Assert.Equal(6000, bytes.Length);
            Assert.All(bytes, value => Assert.Equal((byte)'x', value));
            Assert.Contains(logger.Warnings, message => message.StartsWith(
                "The end of the stream doesn't point to the correct offset", StringComparison.Ordinal));
        }
        finally
        {
            PdfBoxLogging.LoggerFactory = previous;
        }
    }

    [Theory]
    [InlineData("not a PDF", "Error: Header doesn't contain versioninfo")]
    [InlineData("%PDF-1.4\n1 0 obj\n", "startxref marker not found.")]
    public void LoadPDFReadOnlyClosesInvalidOrTruncatedInputWithTheBufferedDiagnostic(string contents, string diagnostic)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(contents);
        TrackingSource source = new(bytes);
        Assert.Equal(diagnostic, Assert.Throws<IOException>(() => Loader.LoadPDF(bytes)).Message);
        Assert.Equal(diagnostic, Assert.Throws<IOException>(() => Loader.LoadPDFReadOnly(source, cancellationToken: TestContext.Current.CancellationToken)).Message);
        AssertSourceClosed(source);
    }

    [Fact]
    public void LoadPDFReadOnlyClosesViewsAndScratchOnMalformedCrossReferenceStream()
    {
        byte[] bytes = ReadFixture("xref-stream-fixture.pdf");
        int widthKey = bytes.AsSpan().IndexOf("/W ["u8);
        Assert.True(widthKey >= 0);
        bytes[widthKey + 1] = (byte)'Q';
        TrackingCache cache = new();
        TrackingSource source = new(bytes);

        const string Diagnostic = "Cross-reference stream missing /W entry.";
        Assert.Equal(Diagnostic, Assert.Throws<IOException>(() => Loader.LoadPDF(bytes)).Message);
        Assert.Equal(Diagnostic, Assert.Throws<IOException>(() => Loader.LoadPDFReadOnly(
            source, streamCacheCreateFunction: () => cache, cancellationToken: TestContext.Current.CancellationToken)).Message);
        Assert.Single(source.Views);
        Assert.Equal(1, cache.CloseCount);
        AssertSourceClosed(source);
    }

    [Fact]
    public void LoadPDFReadOnlyPropagatesSourceIoFailureAndClosesEarlierViews()
    {
        IOException failure = new("Range unavailable");
        TrackingSource source = new(ReadFixture("xref-stream-fixture.pdf"))
        {
            BeforeView = count =>
            {
                if (count > 0)
                {
                    throw failure;
                }
            }
        };
        IOException error = Assert.ThrowsAny<IOException>(() => Loader.LoadPDFReadOnly(
            source, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Same(failure, error.InnerException);
        Assert.Single(source.Views);
        AssertSourceClosed(source);
    }

    [Fact]
    public void LoadPDFReadOnlyClosesTheSourceOnCacheFactoryFailure()
    {
        TrackingSource source = new(ReadFixture("classic-xref-fixture.pdf"));
        InvalidOperationException failure = new("Cache unavailable");
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() =>
            Loader.LoadPDFReadOnly(source, streamCacheCreateFunction: () => throw failure, cancellationToken: TestContext.Current.CancellationToken)));
        Assert.Empty(source.Reads);
        AssertSourceClosed(source);
    }

    [Fact]
    public void LoadPDFReadOnlyDecryptsWithThePasswordAndClosesViewsOnPasswordFailure()
    {
        byte[] bytes = EncryptionTest.CreateRc4EncryptedFlateStreamPdf();
        using PDDocument buffered = Loader.LoadPDF(bytes, "test");
        using Stream? expected = ((PDContentStream)buffered.GetPage(0)).GetContents();
        TrackingSource readable = new(bytes);
        using (PDDocument document = Loader.LoadPDFReadOnly(readable, "test", cancellationToken: TestContext.Current.CancellationToken))
        {
            using Stream? actual = ((PDContentStream)document.GetPage(0)).GetContents();
            byte[] decoded = ReadBytes(actual);
            Assert.Contains("Issue420", Encoding.ASCII.GetString(decoded), StringComparison.Ordinal);
            Assert.Equal(ReadBytes(expected), decoded);
        }
        AssertSourceClosed(readable);

        TrackingSource rejected = new(bytes);
        Assert.Throws<InvalidPasswordException>(() => Loader.LoadPDFReadOnly(rejected, "wrongpassword", cancellationToken: TestContext.Current.CancellationToken));
        Assert.NotEmpty(rejected.Views);
        AssertSourceClosed(rejected);
    }

    [Fact]
    public void LoadPDFReadOnlyClosesWithoutReadingAnAlreadyCanceledSource()
    {
        TrackingSource source = new(ReadFixture("classic-xref-fixture.pdf"));
        CancellationToken canceled = new(canceled: true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            Loader.LoadPDFReadOnly(source, cancellationToken: canceled)).CancellationToken);
        Assert.Empty(source.Reads);
        AssertSourceClosed(source);
    }

    [Fact]
    public void LoadPDFReadOnlyChecksCancellationBetweenShortSourceReads()
    {
        using CancellationTokenSource cancellation = new();
        TrackingSource source = new(ReadFixture("classic-xref-fixture.pdf"), maxReadSize: 37)
        {
            OnRead = cancellation.Cancel
        };
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            Loader.LoadPDFReadOnly(source, cancellationToken: cancellation.Token)).CancellationToken);
        Assert.Single(source.Reads);
        AssertSourceClosed(source);
    }

    [Fact]
    public void LoadPDFReadOnlyClosesViewsAndScratchWhenCanceledAfterViewCreation()
    {
        using CancellationTokenSource cancellation = new();
        TrackingSource source = new(ReadFixture("classic-xref-fixture.pdf"))
        {
            OnView = cancellation.Cancel
        };
        TrackingCache cache = new();
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            Loader.LoadPDFReadOnly(source, streamCacheCreateFunction: () => cache,
                cancellationToken: cancellation.Token)).CancellationToken);
        Assert.NotEmpty(source.Views);
        Assert.Equal(1, cache.CloseCount);
        AssertSourceClosed(source);
    }

    private static void AssertSourceClosed(TrackingSource source)
    {
        Assert.Equal(1, source.CloseCount);
        Assert.True(source.ViewsClosedBeforeSource);
        Assert.All(source.Views, view => Assert.True(view.IsClosed()));
    }

    private static byte[] ReadFixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static byte[] ReadBytes(Stream? input)
    {
        using MemoryStream output = new();
        input?.CopyTo(output);
        return output.ToArray();
    }

    private static (TrackingSource Source, long PayloadStart) BuildPdf(long payloadLength, bool indirectLength = false,
        long? declaredLength = null)
    {
        long length = declaredLength ?? payloadLength;
        string lengthEntry = indirectLength ? "5 0 R" : FormattableString.Invariant($"{length}");
        const string Header = "%PDF-1.4\n";
        const string Catalog = "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n";
        const string PageTree = "2 0 obj\n<< /Type /Pages /Count 1 /Kids [3 0 R] >>\nendobj\n";
        const string Page = "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents 4 0 R >>\nendobj\n";
        string beforeStream = Header + Catalog + PageTree + Page;
        string prefix = beforeStream + $"4 0 obj\n<< /Length {lengthEntry} >>\nstream\n";

        const string StreamEnd = "\r\nendstream\nendobj\n";
        string lengthObject = FormattableString.Invariant($"5 0 obj\n{length}\nendobj\n");
        long lengthOffset = prefix.Length + payloadLength + StreamEnd.Length;
        long xrefOffset = lengthOffset + lengthObject.Length;
        long[] offsets = [Header.Length, Header.Length + Catalog.Length,
            Header.Length + Catalog.Length + PageTree.Length, beforeStream.Length, lengthOffset];
        string rows = string.Concat(offsets.Select(offset => FormattableString.Invariant($"{offset:D10} 00000 n \n")));
        string suffix = StreamEnd + lengthObject + "xref\n0 6\n0000000000 65535 f \n" + rows +
            FormattableString.Invariant($"trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");
        return (new TrackingSource(Encoding.ASCII.GetBytes(prefix), payloadLength, Encoding.ASCII.GetBytes(suffix)),
            prefix.Length);
    }

    private sealed record SourceRead(long Start, int Requested, int Count);

    // Represent the large stream as a virtual run of bytes between a real PDF prefix and suffix.
    private sealed class TrackingSource(byte[] prefix, long gapLength = 0, byte[]? suffix = null,
        int maxReadSize = int.MaxValue) : RandomAccessRead
    {
        private long _position;
        private long SuffixStart => prefix.Length + gapLength;

        public List<SourceRead> Reads { get; } = [];
        public List<RandomAccessReadView> Views { get; } = [];
        public Action? OnRead { get; init; }
        public Action? OnView { get; init; }
        public Action<int>? BeforeView { get; init; }
        public int CloseCount { get; private set; }
        public bool ViewsClosedBeforeSource { get; private set; }
        public long BytesRead => Reads.Sum(read => (long)read.Count);
        public int MaxReadRequest => Reads.Max(read => read.Requested);

        public long BytesReadInRange(long start, long end) =>
            Reads.Sum(read => Math.Max(0, Math.Min(end, read.Start + read.Count) - Math.Max(start, read.Start)));

        public int Read()
        {
            byte[] next = new byte[1];
            return Read(next, 0, 1) == 1 ? next[0] : -1;
        }

        public int Read(byte[] b, int offset, int length)
        {
            ObjectDisposedException.ThrowIf(IsClosed(), this);
            if (IsEOF())
            {
                return -1;
            }

            int count = Math.Min(length, maxReadSize);
            if (_position < prefix.Length)
            {
                count = (int)Math.Min(count, prefix.Length - _position);
                prefix.AsSpan((int)_position, count).CopyTo(b.AsSpan(offset, count));
            }
            else if (_position < SuffixStart)
            {
                count = (int)Math.Min(count, SuffixStart - _position);
                b.AsSpan(offset, count).Fill((byte)'x');
            }
            else
            {
                count = (int)Math.Min(count, Length() - _position);
                suffix!.AsSpan((int)(_position - SuffixStart), count).CopyTo(b.AsSpan(offset, count));
            }

            Reads.Add(new SourceRead(_position, length, count));
            _position += count;
            OnRead?.Invoke();
            return count;
        }

        public long GetPosition() => _position;
        public void Seek(long position) => _position = position;
        public long Length() => SuffixStart + (suffix?.Length ?? 0);
        public bool IsClosed() => CloseCount != 0;
        public bool IsEOF() => _position >= Length();

        public RandomAccessReadView CreateView(long startPosition, long streamLength)
        {
            BeforeView?.Invoke(Views.Count);
            RandomAccessReadView view = new(this, startPosition, streamLength);
            Views.Add(view);
            OnView?.Invoke();
            return view;
        }

        public void Close()
        {
            ViewsClosedBeforeSource = Views.All(view => view.IsClosed());
            CloseCount++;
        }
    }

    private sealed class TrackingCache : RandomAccessStreamCache
    {
        private readonly RandomAccessStreamCacheImpl _inner = new();
        public int BuffersCreated { get; private set; }
        public int CloseCount { get; private set; }

        public IO.RandomAccess CreateBuffer()
        {
            BuffersCreated++;
            return _inner.CreateBuffer();
        }

        public void Close()
        {
            CloseCount++;
            _inner.Close();
        }
    }

    private sealed class RecordingLogger : ILoggerFactory, ILogger
    {
        public List<string> Warnings { get; } = [];
        public ILogger CreateLogger(string categoryName) => this;
        public void AddProvider(ILoggerProvider provider) => throw new NotSupportedException();
        public void Dispose() { }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                Warnings.Add(formatter(state, exception));
            }
        }
    }
}
