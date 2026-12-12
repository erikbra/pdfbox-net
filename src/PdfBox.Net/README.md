# PdfBox.Net.Core

Core .NET port of Apache PDFBox for working with PDF documents.

This package contains the main PDF model, COS objects, parser, filters, writer,
text extraction, rendering entry points, form handling, annotations, and
standard-security support. The package ID is `PdfBox.Net.Core`; the assembly
and namespaces remain `PdfBox.Net`. It depends on `PdfBox.Net.IO` and
`PdfBox.Net.FontBox`, matching the Java PDFBox module split.

Install:

```sh
dotnet add package PdfBox.Net.Core
```

Typical usage:

```csharp
using PdfBox.Net;
using PdfBox.Net.PDModel;
using PdfBox.Net.Text;

using PDDocument document = Loader.LoadPDF("input.pdf");
string text = new PDFTextStripper().GetText(document);
```

## Reading from a seekable source

```csharp
using PdfBox.Net;
using PdfBox.Net.IO;
using PdfBox.Net.PDModel;

using PDDocument document = Loader.LoadPDFReadOnly(
    new RandomAccessReadBufferedFile("input.pdf"));
Console.WriteLine(document.GetNumberOfPages());
```

To supply your own page cache, implement `RandomAccessRead` over a stable byte
source and return bounded, independently closable views from `CreateView`.
`LoadPDFReadOnly` takes ownership of the source at entry and closes it on failure
or cancellation. On success, the document keeps the source and raw stream views
alive until disposal. Use the document from one thread at a time and dispose any
streams or decoded views you opened before disposing it. Treat this document as
read-only. Its save methods throw `InvalidOperationException`.

The parser reads PDF syntax through a small page buffer and can retain raw stream
ranges without copying their payload. Recovery scans can still read large ranges.
Cross-reference data and compressed objects are parsed during loading. Filters
and encryption can materialize individual streams. Supply
`streamCacheCreateFunction` to choose the document-owned scratch cache for decoded
streams. The input page cache belongs in the source.

Cancellation is checked during loading between reads for PDF syntax and at parser
checkpoints. A synchronous source or filter call runs until it returns. The token
does not apply to later reads from the returned document.

Rendering needs a concrete backend package. Reference `PdfBox.Net.Rendering`
for the supported full stack and register it at process startup. That package
registers both the SkiaSharp renderer and the ImageMagick-backed image/color
providers for JPX/JPEG2000, CMYK JPEG, TIFF import, and ICC conversion.

Applications that only parse, inspect, edit, save, or extract text can use
`PdfBox.Net.Core` without the rendering package. Public-key encrypted PDFs need
`PdfBox.Net.Cryptography`.
