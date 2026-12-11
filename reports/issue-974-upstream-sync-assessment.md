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
- The upstream Maven build passed at the exact release SHA. The full local .NET 10 suite passed 1,728 tests with 14 skips, including two Windows-only tests, and no failures. The Java-to-.NET API gate passed with zero unreviewed differences and unchanged ratchet thresholds. Hosted runtime parity and platform checks are tracked on the associated pull request.

## Runtime text parity follow-up

The hosted corpus found one spacing regression in the Apache `PDFBOX-5920` text fixture. The CFF private dictionary preserved `nominalWidthX` as an operand list containing `650`. The native font reader only read scalar numbers, so it used the space charstring delta `-511` directly and fell back to a space width of `490`. Reading the single numeric operand restores the Java space width of `139` and preserves the intended word spaces.

At the pinned Java revision, text extraction returned `Ce guide va vous permettre de découvrir` before the line ending. The focused .NET regression reproduced `Ceguide va vouspermettrededécouvrir` before the repair and matched the Java text and both measured widths afterwards. The fixture comes from the audited Apache checkout. The API ratchet and per-fixture acceptance criteria are unchanged.

## Runtime render category migration

The [June GitHub run](https://github.com/erikbra/pdfbox-net/actions/runs/28461084821/job/84349319303)
recorded 37 foreground-shape matches and five named glyph-raster matches.
The [3.0 sync run](https://github.com/erikbra/pdfbox-net/actions/runs/48814599111/job/150087916442)
recorded 39 foreground-shape and three glyph-raster matches.

| Fixture | Runtime glyph rows | Unmatched foreground pixels at the existing two-pixel tolerance | Large pixel differences |
| --- | ---: | ---: | ---: |
| `PDFBOX-3038-001033-p2.pdf` | 1,747 in both runtimes | 0 | 0.0272% |
| `PDFBOX-3062-002207-p1.pdf` | 1,329 in both runtimes | 0 | 0.0858% |

Both fixtures still pass the named glyph-raster comparison with identical glyph
geometry. The classifier now assigns them to its earlier foreground-shape check.
The two category ceilings move from 37/5 to 39/3. The combined ceiling is 42 and
the allowed totals for known and unexpected divergences are both zero.
