# Issue 968 upstream synchronization assessment

## Upstream scope

Apache PDFBox `trunk` moved from `5b8f299279455a437488cf47ea67139a85a3b75f` to
`90275c4c8adc779dca4cde73c1fd50fbd288d48e`. The issue snapshot through `0dd2266`
contains 76 commits. Five additional commits at review time clean up Java tests and
build documentation. The complete range contains 81 commits and changes 77 paths.
The [per-file log](issue-968-upstream-sync-log.json) accounts for every changed path.
Both CI references and the watcher baseline point to the checked upstream revision.

## Code and test parity

| Area | Implementation and verification |
| --- | --- |
| FontBox | Validates CFF index counts, extracts ROS from the first top dictionary and multiplies its matrix with the first Font DICT matrix where appropriate. The native ROS path retains the buffered source reader. Type 1 bounds nested calls and Type 2 uses the upstream cumulative subroutine budget. Matrix, signed fixed-point, inherited one-byte CMap and empty mapping checks are covered. The C# TrueType CMap sentinel preserves an initial U+0000 group. Existing TrueType and subset tests run for the cmap validation and OS/2 subset header changes. |
| PDF fonts | CID widths retain ranges, prioritize explicit widths and compute weighted averages. Native tests cover small overlapping ranges, width lookup and averages. The Type 2 descendant uses matching substitute font names before reusing the PDF's glyph mapping. Existing substitute and embedded-font suites cover the font selection paths. GlyphList tests cover ligature names and component fallback. The adapted Type 0 Unicode fallback already preserves supplementary characters. |
| Filters and functions | The filter tests exercise all six PDF whitespace characters and final ASCII85 tuples at EOF. Existing function tests run for complete range handling, stitched-function validation and calculator exception translation. New checks cover Type 4 integer `not`, large numeric ordering and zero-length `roll`. ASCII85 continues exposing the native .NET Stream API. |
| Page tree and encryption | Existing suites cover page add, insert and removal and encryption round trips. New code guards ancestor count updates and validates decryption key metadata. The MarkInfo setter, security-handler flag and SASLprep scalar comparisons already had the upstream behavior. |
| Extraction | Native tests cover outermost ActualText over nested content, supplementary characters in an RTL run, and bead grouping on rotated pages with an offset crop box. The stripper also resets marked content at each page and accepts empty word-position lists. The example draws bead rectangles on the PDF in page user space. |
| Signatures, forms and rendering | Native tests exercise both signature template paths with legacy and user-space coordinates, and inspect the size selected for a multiline field. The Skia peer tracks visibility-expression arrays along the active path by identity, preserving repeated acyclic expressions. Existing rendering tests run for optional content. |
| Glue and documentation | Dictionary, parser, ink and matrix documentation follows the changed Java comments. The AWT constructor qualification and shading patch visibility changes had no corresponding .NET behavior delta. The XMP parser already validates a complete end packet before using its value. |

The mapped debugger is a headless document inspector. The three changed Swing
features remain deferred in the per-file log since the C# pane types have no
mouse, overlay or formatted document rendering path. The existing native stream
text reader already disposes its decoded stream. The Java dependencies,
FOP glyph-layout changes and raster reference image have no corresponding .NET
build or fixture change. The native form test checks the selected font size directly.

The log identifies deferred upstream test cases and the native coverage available
for each file. No crafted resource exhaustion, recursion or short-input fixtures were
copied. The complete upstream JUnit matrix is beyond this batch.

## Traceability

Canonical inventory generation at the exact revision found **1,091 mapped production
paths and zero missing paths**. This batch filled nine existing production
traceability gaps. The inventory still records 199 older source paths without a
traceability row and one source without a provenance marker. Those counts describe
mapping coverage. The per-file log retains the three deferred debugger changes and
three deferred test mappings separately.


## Validation

- .NET 10 Release solution build passed with zero errors. The existing package
  advisories and obsolete API warning were still present.
- The full .NET Release suite passed with **1,998 passing, 0 failing, 21 existing
  skips**. This includes 25 more passing cases than the original baseline.
- The initial focused run exposed a fixture setup difference in when a font reads
  `ToUnicode`. The rebuilt test attaches its CMap before constructing the font
  and verifies the mapped Unicode value before extracting the text.
- The exact upstream Java application built with the repository's CI Maven command.
  The API review gate was checked against the same upstream revision without
  threshold adjustments. Runtime corpus validation for the candidate runs in PR CI.
- The canonical inventory and whitespace checks passed.
