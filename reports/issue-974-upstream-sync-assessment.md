# Apache PDFBox 3.0 upstream sync for issue #974

The release branch moves from `2902dd4e5fcca22bda75327a5570c0ea9936a904` through `ef2191b0a027c49f663ac266609e041b39e43889`. The range contains 552 commits and 420 changed paths. The [per-path audit](issue-974-upstream-sync-log.json) records 304 synchronized or platform-disposed paths, 115 partial or deferred paths, and one upstream deletion retained for native API compatibility.

The canonical scan maps all 1,096 scoped Java production paths and reports 21 with incomplete behavior parity. The existing scope excludes `pdfbox-layout-fop`, `preflight`, and `preflight-app`. Both release CI jobs pin the audited Java revision. See the [inventory state](upstream-port-coverage-state.json) and [tracking state](upstream-sync-state.json).

## Behavior ported

- Ported defensive stream decoding and object traversal changes, cache-owned decoded views, literal line-ending normalization, and literal byte-preserving PDF serialization.
- Brought forward exact-signature incremental writing, byte-range checks, and standard protection defaults and permissions. The owner/user distinction drives the release CLI handling of output encryption.
- Ported Type 0/CID font handling and substitution, TrueType grid fitting, opt-in renderer/printing hinting, and updated CMaps and font fixtures.
- Ported tagged text handling and ActualText through core and glyph layout, FDF XML escaping, color-space clamping, calibrated color transforms, and safe annotation appearance generation.
- Brought forward shared merge changes and destination remapping in split output. Existing public 3.0 color-space constructors and optional native resource-cache implementation contracts remain supported.

## Open behavior and verification

- The Java trailer rebuild pipeline does not map onto the eager native parser. Its recovery work is tracked with issue #651.
- Complete tagged structure partitioning across split documents, Java raster shading and soft masks, the optimized JPEG2000 probe, and some desktop and typed-XMP behaviors require native follow-up. The path audit identifies the exact affected classes and preserves their prior full-sync provenance.
- Java-only fixture and assertion changes without native equivalents are reported as deferred. No Java reference raster baseline is treated as a native Skia result.
- The upstream Maven build passed at the exact release SHA. The full local .NET 10 suite passed 1,727 tests with 14 skips, including two Windows-only tests, and no failures. The Java-to-.NET API gate passed with zero unreviewed differences and unchanged ratchet thresholds. Hosted runtime parity and platform checks are tracked on the associated pull request.
