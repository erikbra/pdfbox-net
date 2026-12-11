# Issue 971 upstream synchronization assessment

The batch reviews Apache PDFBox `trunk` from `90275c4c` through `facfdc39`.
It includes the `ab1dc7e` snapshot from [issue #971](https://github.com/erikbra/pdfbox-net/issues/971).
The [per-path log](issue-971-upstream-sync-log.json) accounts for 181 paths across 151 commits.
The tracked commit and both CI references identify the exact inspected Apache revision.

## Code and test coverage

| Area | Port and verification |
| --- | --- |
| PDF streams and parsing | Filtered readers use the document stream cache and release decoded buffers. Coverage checks cache ownership, ordinary literal string line endings and byte-preserving serialization. The native eager parser already processes compressed object streams once. Additional normal fixture coverage runs through the existing extraction and rendering suites. |
| PDF model and rendering | Full-width COS integer equality, name and number tree visit tracking, shared clone work, sampled-function allocation, calculator budgets, page-local text state, font alternatives, colorant type checks and tiling cache equality follow the upstream changes or the native equivalents in the per-path log. |
| Standard and public-key encryption | The default is AES-256. Standard authentication checks the owner first and applies verified permissions to user access. Native tests cover binary string serialization, password validation, public-key encryption and verification of encrypted command output. |
| Signatures | Byte-range validation checks the signature contents gap and the file length. Tests cover an original revision and an appended revision. The native `PDDocument` incremental serializer checks the exact added signature and its placeholder positions. |
| FontBox and I/O | Font loading now checks table and offset bounds, avoids repeated reads for composite glyphs, and uses the observed stream and table sizes when allocating. I/O closes unused buffers and streams, corrects EOF positions and coherently releases scratch pages. The local FontBox regression run passed 349 tests with five existing skips. |
| Tools, examples and XMP | Tool paths preserve encryption and applicable permissions, the highlighter escapes a literal search term, and XMP updates use the existing XML model. The per-path log identifies Java-specific Swing and XMP paths which need a separate parity change. |

## Explicit dispositions

The exact upstream inventory contains 1,093 in-scope Java production paths and 1,093
mapped .NET paths. The per-path log records 132 in-sync or applicable adaptations
and 49 manual dispositions, including 39 deferred or partially mapped test paths.
The ten production dispositions concern the native parser’s missing
brute-force recovery path, AWT raster shading and cloudy annotation appearances,
FDF flags, interactive Swing operations, and Java XMP typed properties.
These paths retain their prior per-file sync provenance.

The log records the test disposition for every reviewed production path and
every changed upstream test. Defensive resource limits were ported using
normal native regression cases. Deliberate resource exhaustion and malformed
security fixtures were deferred where the Java tests depend on those inputs.
The Java COS writer’s incremental setter is represented by the native
`PDDocument` signing path, which owns incremental serialization.

## Validation

- The Apache Maven `app` build succeeded at `facfdc39`.
- The .NET 10 Release solution built with zero errors. The full local suite passed
  2,031 tests with zero failures and 21 skips, including three Windows-only tests.
- Canonical inventory generation and the independent per-path audit succeeded.
  The audit found zero missing, extra or duplicate changed paths.
