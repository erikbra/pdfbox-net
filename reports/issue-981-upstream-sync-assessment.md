# Apache PDFBox 3.0 sync for issue #981

The [upstream comparison](https://github.com/apache/pdfbox/compare/ef2191b0a027c49f663ac266609e041b39e43889...0ac5846eaa8939be39807c4a33b21fd7490d7dba) contains eight commits and five changed paths. It includes the issue's original commit `ac251b8` and the subsequent revisions of PDFBOX-6410. Both release CI comparisons and the [tracking state](upstream-sync-state.json) now use `0ac5846eaa8939be39807c4a33b21fd7490d7dba`.

## Behavior and test coverage

| Class | Source similarity and adaptation | Upstream test parity |
| --- | --- | --- |
| `PDCIDFont` | High. Separate DW2 defaults from W2 parsing. The native loop advances past malformed entries so a non-numeric CID cannot stall parsing. | No new Java test. Native coverage checks defaults, ranges, explicit triples and a malformed entry. Existing Java horizontal width fixtures are outside this change. |
| `SampledImageReader` | Adapted. A positive integer in the environment variable `org.apache.pdfbox.pdmodel.graphics.image.maximagesize` overrides the 1,000,000,000-byte default. The port checks both source components and expanded RGB storage without overflowing. Invalid dimensions and nonpositive bit depths raise `IOException`. | No new Java test. Native coverage checks invalid overrides, exact boundaries, CMYK, grayscale expansion, inline images and extreme dimensions. Java raw raster and subsampling checks remain deferred because this port uses a packed 1–8 bit reader. |
| `PDFStreamParser` | Adapted. Recognize EI adjacent to the last sample, keep following tokens on sequential input and retain the native writer’s line-break handling. | Converted the PDFBOX-6412 test with two page streams and verified all five image bytes. Other Java parser fixtures deferred in #974 remain outside this change. |
| `XMPSchema` | Adapted. Move x-default first while preserving unlabelled entries and relative order. Parsed XML edits remain in the metadata tree used by the serializer. | No new Java test. Native coverage checks empty and unlabelled lists, repeat ordering, adding a default and editing a parsed packet. Java date-list and merge cases remain deferred pending corresponding typed operations. |

The added `TestCOSString` assertion for a doubly padded hexadecimal string is converted directly. Both test changes in the upstream comparison are covered. The raster setting bounds computed raster sizes. It does not impose a global memory limit on image codecs or filter decompression.

## Traceability and validation

- The [path audit](issue-981-upstream-sync-log.json) records all five changes. Its `delta_status` describes this range. Full-file status retains the [previous assessment](issue-974-upstream-sync-assessment.md) for `SampledImageReader` and `XMPSchema`, including their prior full-sync markers.
- All nine affected C# files have conversion, normalization and traceability entries. The [inventory](upstream-port-coverage-state.json) maps 1,096 of 1,096 scoped production files with 21 pre-existing partial rows.
- Release builds passed 100 focused core tests and all 51 XmpBox tests with zero skips. The full solution and runtime corpus are left to hosted CI.
- The [API comparison](pdfbox-api-surface-analysis.md) passed the existing ratchet with zero unreviewed differences. The new public `ReorganizeAltOrder` method reduces missing Java members from 843 to 842.
