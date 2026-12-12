# Issue 651 — incremental xref recovery

On 2026-12-12, both PdfBox.Net loaders retained the indexed field value in
both [PDFBOX-6201](https://issues.apache.org/jira/browse/PDFBOX-6201) examples.
Apache trunk lost it in the first. All loads returned one page.

| Input | Apache trunk | LoadPDF (bytes) | LoadPDFReadOnly (seekable) |
| --- | --- | --- | --- |
| [pdfbox-6201-1.pdf](https://issues.apache.org/jira/secure/attachment/13081903/pdfbox-6201-1.pdf) | empty | John Doe | John Doe |
| [pdfbox-6201-2.pdf](https://issues.apache.org/jira/secure/attachment/13081902/pdfbox-6201-2.pdf) | John Doe | John Doe | John Doe |
| Generated, unindexed blank field | empty | Ada | Ada |
| Generated, oversized object number | Ada | Ada | Ada |
| Generated, unindexed blank field and invalid in-range offset | empty | Ada | Ada |

Compared PdfBox.Net `81adf69b` with Apache trunk
[`219aa3e7`](https://github.com/apache/pdfbox/commit/219aa3e7d37ed3ac59bb857e78633664e5d19284)
using the `facfdc39` app jar with updated classes first on the classpath.
The Java parser sources were unchanged between those revisions. Read
`getDocumentCatalog().getAcroForm(null).getField("name").getValueAsString()`
after loading, without form fixups. For the optional runtime parity manifest
`tools/parity/runtime/upstream-xref-jira-manifest.txt`, set `PDFBOX_6201_DIR`
to the directory containing the two downloads. The ordinary load check alone
misses this field-level divergence.

Both attachments index object 5 at byte 661 via the middle xref stream.
The final stream points object 9 beyond EOF. Only the first file contains a
later unindexed blank copy of object 5. Apache's `XrefParser.checkXrefOffsets`
can replace the whole table with scan results, selecting that copy.
PdfBox.Net's adapted `PDFParser.LoadIndirectObjectsFromXref` skips out-of-range
offsets and searches individually for invalid in-range entries. The third
generated case verifies that recovery also restores the damaged Info entry.

[PDFBOX-5032](https://issues.apache.org/jira/browse/PDFBOX-5032) separated
xref parsing (`2c3ea19cd8`) and trailer parsing (`89b0405e3d`) upstream.
Both tickets remain open. No selective repair change for PDFBOX-6201 landed
in this snapshot. Recheck the cases when upstream changes validation or
brute-force recovery. No parser change is needed for these field values.

`IncrementalXrefRecoveryTest` generates three-revision files independently of
the attachments. No upstream PDFBOX-6201 test exists in this snapshot.
There are no new production ports or source-to-port report rows to add.
