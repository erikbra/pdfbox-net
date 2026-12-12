# Issue 980 upstream synchronization assessment

The [Apache comparison](https://github.com/apache/pdfbox/compare/facfdc392c3da773eccd878bcd23128d826bf9cb...219aa3e7d37ed3ac59bb857e78633664e5d19284)
covers eight commits on `trunk`. It includes the `2d051c19` revision reported in
[issue #980](https://github.com/erikbra/pdfbox-net/issues/980). Both CI defaults and the
tracking state now reference `219aa3e7`. The [per-path log](issue-980-upstream-sync-log.json)
lists all six changed paths.

## Source and test parity

| Source | Port and confidence | Test coverage |
| --- | --- | --- |
| PDDeviceNAttributes | High. The existing type guard already matches PDFBOX-6411 and keeps indirect resource lookup. | Native regression in ColorSpaceTest accepts a Separation and rejects DeviceRGB. |
| PDCIDFont | High for valid input. The port splits out /DW2 and retains a deliberate guard in /W2. The upstream loop can revisit a nonnumeric entry indefinitely. The C# loop advances. | Native regression in PDTrueTypeFontAndCIDType2Test covers defaults, ranges, individual triples and recovery after a nonnumeric entry. |
| SampledImageReader | Adapted. Native buffer limits and wide offsets stand in for Java raster-construction checks. Invalid sizes and bit depths raise IOException. | ImageFactoryTest covers invalid rasters and valid packed samples. Separate AWT raw-raster tests remain deferred because the port decodes to RGB arrays. |
| XMPSchema | High for the changed method. The typed and XML paths tolerate absent language attributes and move x-default to the front without reordering other values. | XmpCoreTest exercises empty and unlabelled alternatives, repeated reordering and serialized edits to parsed metadata. Date-list and merge tests from #971 remain deferred. |
| TestCOSString | Direct xUnit conversion of the changed assertion. | Converted both single-space and double-space hexadecimal examples. |
| PDFStreamParserTest and supporting PDFStreamParser | Adapted. A second empty PDStream reproduces the page boundary. Adjacent EI uses bounded lookahead. The native writer's line-break delimiter is still recognized. | Converted PDFBOX-6412. Additional regressions cover embedded EI, end of input and following operators on seekable and sequential streams. |

Both changed upstream tests are converted. Apache changed no other tests in this range.
Five paths are in sync. XMPSchema retains its previous file revision and manual status
for the unrelated date-list and mergeComplexProperty gaps from #971. The current
language-ordering change is implemented. The conversion, normalization and traceability
reports have entries for all six changed paths and the supporting parser. There are
no missing rows for this batch.

## Local verification

- Release tests on .NET 10 passed 109 focused core cases and all 54 XmpBox cases with no skips.
- The API review and ratchet passed with zero unreviewed differences.
- The canonical inventory mapped 1,093 of 1,093 in-scope Java production paths.
- The local Apache Git diff and the GitHub comparison agree on all six paths.
  The full solution and runtime parity jobs are left to CI.
