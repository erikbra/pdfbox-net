# Issue 1008 upstream synchronization assessment

The [Apache comparison](https://github.com/apache/pdfbox/compare/24b448444e81eeba0b583ed85eda0a27c80065df...1a25632d28d3209f46660fc202f41938d359ab58)
covers 22 commits and 25 changed paths on `trunk`. CI defaults and the tracking baseline
now reference `1a25632d`. The [per-path log](issue-1008-upstream-sync-log.json)
covers every changed path, including the existing manually tracked XMP differences and
deferred Java test mappings.

## Source and test parity

| Area | Port and confidence | Native test coverage |
| --- | --- | --- |
| CMap, CMapParser, Type1Lexer, Type1Parser | High for the changed range, type and length checks. Existing native encodings and lexer implementation are preserved. | Existing CMap and Type1 tests. Upstream malformed-input fixture mappings are deferred. |
| RandomAccessReadBufferedFile | High for the resource lifetime change. The native IO constructor closes the file on initialization errors. | Existing buffered file tests. |
| PDFStreamEngine, Matrix, PDPage | Adapted. Text matrix multiplication reports the values on failure. Page execution now reads simple content streams incrementally with newline separators between streams. The seekable/fallback array path follows the Java implementation by appending a final newline. Configured non-default stream caches continue to decode filtered streams through the existing scratch cache. The random-access interface still buffers the full decoded content when a seekable reader is requested. The native inline-image parser may buffer the remaining nonseekable input. | Ordinary page with adjacent raw and Flate stream operators, parser-reader and seekable-reader checks, split-token and split-literal extraction assertions, custom scratch-cache regression, existing content and rendering suites. |
| PDResources, PDColorSpace | Adapted. Resource creation uses one pending-name set, device defaults check that set, and the existing bool overload remains present. | Native default RGB alias and direct default-name resolution. Upstream malformed and recursive fixture tests remain deferred. |
| StandardSecurityHandler, PDJavascriptNameTreeNode, PDType3CharProc, PDFontSetting | High for changed values and argument validation. The JavaScript name tree retains a null entry for a dictionary describing another action, while preserving the existing C# generic interface. | Ordinary default font setting, existing encryption, interactive and font tests. Exact malformed-input regressions deferred. |
| PDCIDFontType2 | Adapted. Native Type 0 font encoding implements UTF16 surrogate-pair bytes and rejects supplementary input for UCS2 encoding. | Native GB1 encoding and Unicode roundtrip, with UCS2 rejection. The upstream Windows-font test fixture remains deferred. |
| SignatureOptions | High for replacement and parse-failure ownership. | Native repeated valid visual signature replacement test. |
| XMPSchema, DomXmpParser, XmpSerializer | Adapted. Existing DOM-backed language operations tolerate absent xml:lang. XML parsing and serialization already retain nested and attribute-only structured resources. The native XMP schema facade does not expose the full Java typed structured graph; the existing manual sync status for parser and schema remains. | Native nested and attribute-only resource roundtrip and existing XMP suites. Exact typed-field tests remain deferred. |

The inventory maps 1,093 of 1,093 in-scope production Java paths. Conversion,
normalization and traceability records include the changed production files and
native support paths. The log explicitly identifies the unmapped Type1 regression
and deferred XMP and color-space tests. No crafted vulnerability or resource-exhaustion
fixtures were copied.

## Verification

- The source checkout, tracking commit and CI defaults all reference the exact upstream commit.
- The configured upstream branch remains `trunk`.
- Canonical parity inventory and whitespace validation passed.
- The first guarded .NET Release build completed. The initial local run and first CI run found two content-stream compatibility failures. The fixes retain the configurable stream cache and match Apache's newline between stream parts, with assertions for both split operators and split literals. The coordinator will record the final build and test status.
- The API surface gate passed against the exact upstream checkout: 897 reviewed deltas, 0 unreviewed, with the ratchet baseline unchanged.
