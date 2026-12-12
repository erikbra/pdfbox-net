# Barcode scanning as an optional utility

**Decision (2026-12-12).** Intentionally defer barcode scanning under
[#659](https://github.com/erikbra/pdfbox-net/issues/659). For the
[#650](https://github.com/erikbra/pdfbox-net/issues/650) review, classify it as
an optional utility with no current Java parity gap. This completes the
classification. No scanner, image-processing heuristics, public API or barcode
dependency is being added.

## Evidence

[PDFBOX-2124](https://issues.apache.org/jira/browse/PDFBOX-2124) remains open
and unresolved. Its attachments include `PdDocumentBarcodeScanner.java`,
`PdPageBarcodeScanner.java` and a sample PDF. The proposal filters and rotates
regions of scanned images for decoding with ZXing. The unreleased 4.0.0 target
alone does not establish an accepted API.

At [Apache PDFBox 219aa3e](https://github.com/apache/pdfbox/tree/219aa3e7d37ed3ac59bb857e78633664e5d19284),
the following search found only font selection in `FontMapperImpl`, a FontBox
test font and its setup, and a printing option in `PrintPDF`. Neither proposed
scanner class nor a ZXing dependency appears in the Java sources or Maven files.

```sh
git grep -inE 'bar[ -]?code|zxing|qr[ -]?code|zbar' 219aa3e -- '*.java' '*pom.xml'
```

## When to revisit

Watch [PDFBOX-2124](https://issues.apache.org/jira/browse/PDFBOX-2124) during
upstream sync reviews. If Apache accepts a scanner API, open a port issue
against the accepted Java design and isolate the decoder behind a narrow
utility interface. Independent user demand can prompt a separate optional
package proposal. Start independent implementation only after PdfBox.Net
explicitly approves that package.
