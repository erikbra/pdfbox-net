# Issue 998 upstream synchronization assessment

The [Apache comparison](https://github.com/apache/pdfbox/compare/219aa3e7d37ed3ac59bb857e78633664e5d19284...24b448444e81eeba0b583ed85eda0a27c80065df)
covers 42 commits and 65 changed paths on `trunk`. Both CI defaults and tracking state
now reference `24b44844`. The [per-path log](issue-998-upstream-sync-log.json) accounts
for every changed path, including Java-only build and fixture changes.

## Source and test parity

| Area | Port and confidence | Native test coverage |
| --- | --- | --- |
| RandomAccessReadBuffer, RandomAccessReadBufferedFile, RandomAccessReadView, SequenceRandomAccessRead, NonSeekableRandomAccessReadInputStream | High for normal cursor behavior. Direct buffer peek and local rewind avoid needless seek operations. The adapted view restores one underlying position and limits access to its length. | Ordinary page, buffer, sequence and view boundary checks plus the existing nonseekable and seekable suites. |
| ScratchFile, Loader, COSString, PDCIDFont | High for the changed behaviors. Native scratch cleanup keeps its existing finally. File FDF loading already closes input on all paths. The native hex parser already applies the start offset to the final digit, and the CID width reader already advances its index. | Existing cache, FDF and CID suites plus upstream odd-length hexadecimal assertions. |
| PDColorSpace, PDResources, PDIndexed, PDDeviceN, PDDeviceNAttributes, PDDeviceNProcess, PDSeparation | Adapted. Named color-space creation tracks ordinary and default resource resolution, uses native indirect caching, rejects forbidden nested color-space classes, and preserves native type hierarchy. | Ordinary default RGB alias lookup and existing Indexed, Separation, DeviceN and colorant tests. Exact malformed color-space and recursive fixtures remain deferred. |
| PDTristimulus, PDCIEDictionaryBasedColorSpace | High for ordinary numeric semantics. Tristimulus access dereferences numeric entries, defaults missing entries to zero, and CIE dictionary arrays use valid defaults. `ToString` uses invariant .NET float formatting. | Numeric indirect tristimulus and formatting check, existing CIE conversion suites. |
| BeginInlineImage, PDInlineImage, SampledImageReader | Adapted. Native stream context controls early nonstencil image skipping, filter output is bounded per decoding stage, stop-filter reads reuse the decoder, and packed raster storage honors the upstream configurable budget. | Ordinary two-filter and stop-filter roundtrip, existing inline image and stencil tests. Upstream crafted exhaustion and malformed image tests are deferred. |
| PDFRenderer, PageDrawer | Adapted. A virtual renderer hook supports native image XObjects and inline images under quality/bicubic downscale thresholds. The default Skia single-pass sampling and stencil-mask compositor retain their existing native behavior. Missing shading patterns already render transparently. | Native renderer subclass verifies that its override is used for a small XObject and is not called for an unscaled one. Existing rendering and stencil suites. |
| CreateSignature, CreateVisibleSignature, CreateVisibleSignature2 | High for the changed signing options. Both signing paths use the larger reservation, including nonvisual visible-signature calls. | Native local certificate signing and actual CMS checks for internal/external, visual/nonvisual, and revision capacity. |
| SigUtils, CertInformationCollector, AddValidationInformation | Adapted. Example instructions and snapshot traversal are ported. CRL VRI creation follows the new upstream location. Existing differences in CRL hashing and issuer recursion remain recorded as manual sync. | Native example suites. Java offline PKI, network verification, and live CRL/TSA matrices remain deferred. |

The Apache JUnit migration to Maven-managed fixture downloads and the relocated and
new offline/online signature test infrastructure cover substantially more cases than
this native batch. Existing native tests remain available, focused ordinary behavior
regressions were added, and the per-path log marks deferred test mappings explicitly.
New Java-only PKI scaffolding and binary signature fixtures stay in Apache. No crafted
vulnerability or resource-exhaustion fixtures are copied into the native tests.

## Traceability and verification

The canonical inventory maps **1,093 of 1,093** in-scope production Java paths.
Conversion, normalization and traceability rows account for the mapped production
sources and supporting native engine. The per-path log enumerates deferred test
and fixture mappings and the prior signature-validation divergence.

- .NET 10 Release solution build passed with zero errors and existing warnings.
- The full local solution suite passed **2,138 tests, 0 failures, 20 existing skips**.
  The suite included 90 passing example tests, including the new signing cases.
- After further ordinary tests and native cache/logging refinements, the focused
  final core build and test run passed **73 cases, 0 failures, 0 skips**.
- The API surface gate against the exact upstream commit passed with zero unreviewed
  differences and no ratchet or disposition changes. GitHub CI performs the full
  final solution and runtime parity checks.
- Canonical inventory and whitespace checks passed.

- The first PR runtime-parity job stopped because Apache moved the protected signing
  PDF into its core module. The runtime manifest now references the relocated,
  byte-identical fixture at its original position. All 161 corpus entries resolve
  at the pinned upstream commit and the 80 default merge pairs are retained.
  The existing encryption category applies by basename.
