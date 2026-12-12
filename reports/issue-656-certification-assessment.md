# Issue 656 · Certification and incremental signing

[PDFBOX-3699](https://issues.apache.org/jira/browse/PDFBOX-3699) remains open.
Apache added certification checks to the signing examples in r1786064 and
r1786065. The report about Acrobat flagging a visible approval remains unresolved.
This change follows the existing example and leaves core signing policy unchanged.

## Comparison on 2026-12-12

The reference was Apache PDFBox 4.0.0-SNAPSHOT trunk at `219aa3e7`, using the
`facfdc39` app jar with the changed classes overlaid and the example sources
compiled from trunk. The .NET comparison used the 4.0 preview at `81adf69b` plus this fix.
Both readers identified one page and the same signatures in each JIRA attachment.
The end of each signed revision is `ByteRange[2] + ByteRange[3]`. The certifying
signature is identified by the catalog's `/Perms/DocMDP` reference, independent
of field order. All six have DocMDP permission 2.

| JIRA attachment ID | Sample | Certification end | Approval end | FieldMDP also present |
|---|---|---:|---:|---|
| 12853781 | Original | 75500 | — | Yes |
| 12853782 | PDFBox 2.0.0 | 75500 | 131196 | Yes |
| 12853783 | PDFBox 2.0.4 | 75500 | 127722 | Yes |
| 12854454 | Acrobat module | 80160 | — | Yes |
| 12854455 | Acrobat final | 80160 | 97063 | Yes |
| 12855369 | iText | 37979 | 87309 | No |

Before the fix, the .NET example returned 0 for attachment 12855369 even
though the parsed transform contained 2. Its array enumerator yielded an
indirect object. Java's `SigUtils.getMDPPermission` calls `getObject(i)` to
resolve it. The .NET example now does the same and returns 2 on all six.

Both implementations of `CreateVisibleSignature2` appended a new visible
signature to attachment 12853781 with a temporary self-signed key, rectangle
(100, 200, 150, 50), no image and no TSA. Each retained the full 75,500-byte
prefix, original byte range [0, 59706, 65990, 9510], both transforms and a
150 × 50 approval widget with a normal appearance stream. The readers opened
each other's outputs. The second signature ended at EOF in each run (96,375
bytes for Java and 96,254 for .NET). Serialized lengths can vary.

## Regression coverage and limits

- `TestSigUtils` reproduces the indirect reference after a FieldMDP entry for
  permissions 1 and 2. Both cases returned 0 before the fix. Confidence is high
  for this mechanical lookup change in the adapted `SigUtils` example.
- `TestCreateSignature.TestCreateVisibleSignature2` converts the internal and
  external signing cases with a synthetic certified input and local test key.
  It checks the original bytes, catalog reference, approval widget, both
  revision boundaries and both detached CMS signatures. The original JPEG
  fixture and visual rendering comparison remain deferred.
- All three changed files have conversion and traceability rows. No new
  upstream source mapping or sync revision is needed. JIRA PDFs, signed
  outputs and private keys are excluded from the repository.
- Focused verification passed 28 tests with no skips. The command below
  runs the same selection. CMS checks use signature-only verification.
  Certificate trust, revocation and Acrobat's modification verdict are outside
  this comparison.

```sh
dotnet test tests/PdfBox.Net.Examples.Tests/PdfBox.Net.Examples.Tests.csproj -m:1 \
  --filter 'FullyQualifiedName~TestCreateVisibleSignature2|FullyQualifiedName~TestSigUtils|FullyQualifiedName~Issue957LatestSignatureTest'
```
