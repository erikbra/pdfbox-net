# Reading and rendering large PDFs

For inspection or extraction from a file, use the seekable loader added in
[#979](https://github.com/erikbra/pdfbox-net/pull/979). To put decoded stream
scratch data on disk, supply a temporary file cache.

```csharp
using PdfBox.Net;
using PdfBox.Net.IO;
using PdfBox.Net.PDModel;

using PDDocument document = Loader.LoadPDFReadOnly(
    new RandomAccessReadBufferedFile(path),
    streamCacheCreateFunction: IOUtils.CreateTempFileOnlyStreamCache());
int pages = document.GetNumberOfPages();
```

The loader takes ownership of the source. It closes the source on failure and
the document closes it on disposal. Keep the file unchanged while the document
is open. Dispose any open content streams before disposing the document.
Save operations are disabled. When you need to save changes, allow space for
the full input in memory with `PDDocument.Load` or `Loader.LoadPDF`.

`RandomAccessReadBufferedFile` uses 64-bit offsets and caches up to 1,000
4 KiB pages per reader. Raw PDF streams can remain views into the source.
Recovery scans can still read large regions. Cross-reference data, compressed
objects, decoding and decryption can require additional memory. The temporary
file cache only controls scratch storage.

## Upstream parity for [#652](https://github.com/erikbra/pdfbox-net/issues/652)

Reviewed against Apache PDFBox
[`2d051c19`](https://github.com/apache/pdfbox/tree/2d051c19ea3f55f06a489a844208564ad5716d03)
on 2026-12-12.

- **CID fonts** — [PDFBOX-6175](https://issues.apache.org/jira/browse/PDFBOX-6175)
  is fixed upstream. Both implementations store a wide `/W2` range as one
  interval. The [ported cache fix](../reports/issue-946-upstream-sync-assessment.md)
  reuses indirect descendants and descriptors through the document cache and
  evicts them with page resources. Direct font entries use weak references in
  .NET and [soft references in Java](https://github.com/apache/pdfbox/blob/2d051c19ea3f55f06a489a844208564ad5716d03/pdfbox/src/main/java/org/apache/pdfbox/pdmodel/PDResources.java#L57).
  Collection can cause reparsing, and the two runtimes can collect at different times.
- **Memory mapping** — [PDFBOX-5034](https://issues.apache.org/jira/browse/PDFBOX-5034)
  remains open. Like [Apache's reader](https://github.com/apache/pdfbox/blob/2d051c19ea3f55f06a489a844208564ad5716d03/io/src/main/java/org/apache/pdfbox/io/RandomAccessReadMemoryMappedFile.java#L84-L92),
  `RandomAccessReadMemoryMappedFile` maps the whole file and rejects files
  larger than 2,147,483,647 bytes. Use the buffered reader above for larger files.
  Revisit mapped paging when Apache accepts a design.
- **Rendering** — [PDFBOX-4690](https://issues.apache.org/jira/browse/PDFBOX-4690)
  remains open. The reported failure occurs while drawing an image. Both
  [Apache](https://github.com/apache/pdfbox/blob/2d051c19ea3f55f06a489a844208564ad5716d03/pdfbox/src/main/java/org/apache/pdfbox/rendering/PDFRenderer.java#L324-L395)
  and .NET allocate a full target for `PDFRenderer.RenderImage`. The
  `int.MaxValue` pixel check cannot guarantee sufficient memory for the target,
  decoded images or intermediate surfaces. Halving the DPI reduces the target
  pixel count to about a quarter. The original Java failure remains unverified
  on .NET. Review any accepted upstream fix against each rendering backend.

## Regression checks

[ReadOnlyPdfLoadingTest](../tests/PdfBox.Net.Tests/ReadOnlyPdfLoadingTest.cs)
uses a virtual source with payloads of 24 MiB and over 2 GiB. For these valid
inputs, loading reads at most 32 KiB in requests of at most 8 KiB and skips
the payload interior. These limits describe the fixtures only.

[LargeCidFontMemoryTest](../tests/PdfBox.Net.Tests/LargeCidFontMemoryTest.cs)
checks one `/W2` interval spanning 65,535 CIDs. It measures managed allocations
on the calling thread after warm-up and checks live descendant reuse across
resource wrappers without forcing garbage collection.

```sh
dotnet test tests/PdfBox.Net.Tests/PdfBox.Net.Tests.csproj -c Release -m:1 \
  --filter 'FullyQualifiedName~LargeCidFontMemoryTest|FullyQualifiedName~PDModelResourceContentStreamGapTest|FullyQualifiedName~ReadOnlyPdfLoadingTest|FullyQualifiedName~RandomAccessReadMemoryMappedFileTest|FullyQualifiedName~RandomAccessReadBufferedFileTest'
```
