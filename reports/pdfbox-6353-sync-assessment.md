# PDFBOX-6353 synchronization assessment

This batch ports Apache PDFBox [dc5fbb31](https://github.com/apache/pdfbox/commit/dc5fbb31a9c3aeba8260a2ae1719ddb547e910e7) and [a691def8](https://github.com/apache/pdfbox/commit/a691def8b22896e8f1da490dc7ea4ab57b3459a4) for [PDFBOX-6353](https://issues.apache.org/jira/browse/PDFBOX-6353). The remaining [trunk synchronization](https://github.com/erikbra/pdfbox-net/issues/971) has its own baseline and CI references.

| Source and target type | Previous sync | Current sync | Parity and test coverage |
| --- | --- | --- | --- |
| `PDFMarkedContentExtractor` | `5b8f2992` | `dc5fbb31` | In sync for this change. Both Java regression tests are converted. The extractor retains its existing .NET stream and container handling and now clears overlap positions and unclosed marked content at each page. |
| `PDFTextStripper` | `90275c4c` | `dc5fbb31` | In sync for this change. Mechanical filter integration preserves the page and document resets and the ActualText bypass. Existing extraction fixtures and ActualText tests ran. |
| `OverlappingTextFilter` | New | `a691def8` | In sync for this change. The .NET adapter uses grouped sorted set views for range queries on both axes, with inclusive lower and exclusive upper bounds. Native tests cover both axes and zero or non-finite widths. |
| `PDFMarkedContentExtractorTest` | New | `a691def8` | In sync for this change. The xUnit adaptation uses the .NET marked-content writer and covers enabled and disabled suppression on one page as well as both upstream page-scope regressions. |

All four Java paths have conversion, normalization and traceability records. The standalone native range tests have a conversion record. There are no unresolved conflicts, managed local regions or deferred Java tests in this batch.

## Validation

- Both converted upstream regressions failed against the prior production code. The two same-page cases passed.
- The focused .NET 10 Release run passed all 88 cases with zero skips. It covered the new range and extractor cases, the existing renderer and extraction fixtures, and the ActualText regressions.
