# Apache PDFBox 3.0 sync for issue #1009

The [upstream comparison](https://github.com/apache/pdfbox/compare/d81ba8749bf5a174828af13b93655a3ccde323ee...dbb7599895f4e7857873b511e37ed63129411691) contains 23 commits and 26 changed paths on `3.0`. The release CI comparisons and tracking state use `dbb75998`. The [per-path audit](issue-1009-upstream-sync-log.json) accounts for all 26 paths, comprising 19 synchronized and seven manual or deferred mappings.

The common changes from #1008 were reviewed against the exact 3.0 upstream diff and ported into the existing release implementation. The 3.0 branch retains its own public deprecated color-space factory overloads and restores floor-based rendering dimensions.

## Behavior and upstream-test parity

| Area | Port and confidence | Native test coverage |
| --- | --- | --- |
| CMap, CMapParser, Type1Lexer, Type1Parser | High for the range, type and length checks. Existing native encodings and lexer implementation are preserved. | Existing CMap and Type1 tests. Exact malformed-input fixture mappings remain deferred. |
| RandomAccessReadBufferedFile | High for closing the native file on initialization failure. | Existing buffered file tests. |
| PDFStreamEngine, Matrix, PDPage | Adapted. Matrix multiplication errors report the operand values. Page execution reads simple content streams incrementally with newline separators. The seekable/fallback path appends a final newline. The native non-default scratch cache still decodes filtered streams using the cache. Native inline-image parsing may buffer the remaining nonseekable input. | Adjacent raw and Flate operators, parser and seekable readers, split-token and split-literal text extraction, custom stream-cache checks, existing content and rendering tests. |
| PDResources, PDColorSpace | Adapted. Device defaults consult one pending resource-name set. The 3.0 deprecated `GetColorSpace(name, bool)` and `Create(colorSpace, resources, bool)` forward to the current resolver and ignore the boolean. | Native normal default RGB alias lookup and all four 3.0 upstream deprecated overload assertions. Exact malformed and recursive fixture tests remain deferred. |
| StandardSecurityHandler, PDJavascriptNameTreeNode, PDType3CharProc, PDFontSetting | High for changed values and argument validation. A JavaScript name-tree dictionary describing another action yields a null value while preserving the existing generic API. | Existing encryption, interactive and font tests, and ordinary native default font setting construction. Exact malformed-input regressions are deferred. |
| PDCIDFontType2 | Adapted. Native Type 0 encoding handles supplementary code points as four UTF16 bytes and rejects those values for UCS2 CMaps. | Native Adobe GB1 encoding and Unicode roundtrip plus UCS2 rejection in `PDTrueTypeFontAndCIDType2Test`. The upstream Windows font fixture is deferred. |
| SignatureOptions | High for replacement and parse-failure disposal. The Java 3.0 counterpart closes previous document and random-access source. Native parsing buffers the input once into managed bytes and accepts a caller-owned document through an internal constructor, preserving the public parser API. | Native repeated valid visual signature replacement and failed replacement with an empty input. |
| PDFRenderer | High for the 3.0-specific revert (PDFBOX-6432). Pixel dimensions floor fractional page extents, preserving the native minimum one pixel and saturated integer conversion. | `RenderImageFloorsFractionalPageDimensions` replaces the preceding rounding expectation per the upstream change and checks the minimum dimension. |
| XMPSchema, DomXmpParser, XmpSerializer | Adapted. Existing language operations tolerate absent `xml:lang`. The native XML-backed parser and serializer preserve nested and attribute-only structured resources without inserting `rdf:li`. The typed Java structured graph remains a known manual mapping. | Native XML structure roundtrip and existing XMP suites. Exact Java typed-field and typed-structure construction tests remain deferred. |

The canonical production inventory maps 1,096 of 1,096 in-scope Java paths. Conversion, normalization and traceability records identify every touched production class and the native support paths. The unmapped upstream Type1 test and deferred XMP and color-space fixture tests are recorded in the per-path audit. No crafted vulnerability or resource-exhaustion fixtures were copied.

## Validation

- The local upstream checkout, tracking commit and release-specific CI defaults all reference the exact upstream commit. Both upstream state files retain `3.0`.
- The canonical production inventory and whitespace checks passed.
- The initial CI build found a branch-specific parser constructor difference. The follow-up adapts signature ownership to the existing 3.0 stream parser and retains the original public constructor. Guarded Release testing and final CI verification will be recorded by the coordinator.
- The API surface gate passed against the exact 3.0 upstream checkout: 891 reviewed deltas, 0 unreviewed, with the ratchet baseline unchanged.
