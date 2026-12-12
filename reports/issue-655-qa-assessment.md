# Issue 655 font and glyph assessment

Compared PdfBox.Net `81adf69b` with [Apache PDFBox trunk at 219aa3e](https://github.com/apache/pdfbox/tree/219aa3e7d37ed3ac59bb857e78633664e5d19284) on 2026-12-12.

## [PDFBOX-6175](https://issues.apache.org/jira/browse/PDFBOX-6175) · Resolved upstream

**The range expansion and indirect cache defects no longer apply.** Both versions of
`PDCIDFont` store W and W2 ranges compactly. [Issue 946](issue-946-upstream-sync-assessment.md)
already brought over the indirect CID font and descriptor cache changes.
`PDModelResourceContentStreamGapTest` verifies shared descriptor identity and page eviction.

Direct fonts can still be reparsed after collection. Java `PDResources` retains soft references
and .NET uses weak references, which can expire earlier. Apache kept the soft cache despite
the proposal for strong references. No memory-pressure benchmark or cache policy change here.

## [PDFBOX-2578](https://issues.apache.org/jira/browse/PDFBOX-2578) · Open upstream

**Applies.** Both `Standard14Fonts` implementations look up known aliases. The .NET port
also trims whitespace and strips a prefix ending in `+`. The descriptor-free Type 1 cases in
`FontStubsReplacementTest` recognize `Helvetica` and `ArialMT` but reject `Helvetica~1d3`
and `ArialMT~1d3` as Base 14 fonts. Matching remains unchanged pending an upstream decision.

## [PDFBOX-3759](https://issues.apache.org/jira/browse/PDFBOX-3759) · Open upstream

**Applies to standalone subsets.** Java `TTFSubsetter.writeToStream` and C# `WriteToStream`
renumber glyphs and copy remaining tables byte for byte when `keepTables` is null or
includes their tags. GSUB, GPOS, GDEF and kern can therefore refer to stale glyph IDs.
Both `TrueTypeEmbedder` subset lists omit these tables. The .NET list also retains cmap,
name and post. Separately, the .NET `PDType0Font.Load` stream overload embeds the full
font even when `embedSubset` is true, so that path keeps the original glyph IDs.
This source comparison leaves table selection unchanged.

## [PDFBOX-4951](https://issues.apache.org/jira/browse/PDFBOX-4951) · Resolved upstream

**Reproduced and fixed for opt-in Skia text creation.** The new `SkiaGlyphLayoutProcessorTest`
saves, reloads and renders U+0041 U+030B followed by another A in the bundled Liberation Sans.
Before the fix the double acute was missing above the A. Correcting the rise alone left the
second A displaced. HarfBuzz uses positive Y upward. As in Apache `GlyphLayoutProcessorFop`,
the writer now applies positive rise for an upward offset and reverses the horizontal
placement after each glyph. Existing PDF glyph codes and positions remain untouched.

This is a [native backend adaptation](../docs/glyph-layout-backends.md). The fixture verifies
both accent strokes and the following letter. Full DIN 91379 visual parity with Java AWT/FOP
and the original Noto Sans Mono font remains unverified. The existing Java-generated
DIN fixtures cover text extraction. No new Java mapping or missing conversion row.

## Validation

55 tests passed with no skips in `PdfBox.Net.Tests` using `-m:1`, filtered to
`SkiaGlyphLayoutProcessorTest`, `AbstractGlyphLayoutProcessorTest`,
`FontStubsReplacementTest`, `PDModelResourceContentStreamGapTest` and
`Issue957RenderingTest.UpstreamActualTextFixturesMatchJavaExtraction`.
