# Apache PDFBox 3.0 sync for issue #999

The [upstream comparison](https://github.com/apache/pdfbox/compare/0ac5846eaa8939be39807c4a33b21fd7490d7dba...d81ba8749bf5a174828af13b93655a3ccde323ee) contains 36 commits and 64 changed paths. Both release CI comparisons and the tracking state now use `d81ba874`. The [per-path audit](issue-999-upstream-sync-log.json) identifies 40 synchronized or platform-disposed paths and 24 partial or deferred mappings. The production deltas adapted for #998 are ported to the existing 3.0 source and backend hierarchy.

## Behavior and test coverage

| Area | Port and confidence | Native test coverage |
| --- | --- | --- |
| Random-access readers | High similarity for peek/rewind semantics. Native reads preserve the cursor across buffer, file page, view and sequence boundaries. Scratch-file cleanup retains existing finally handling. | Ordinary boundary checks and the existing reader test suites. |
| Loader, COSString, PDCIDFont | High for changed behavior already present on 3.0, including FDF input ownership, last nibble parsing and advancing the CID width reader. | Existing suites plus the normal odd-length hex assertions. |
| Color-space resources and color types | Adapted default-device color resolution, lookup context, indirect caching and validation to the native class hierarchy. Tristimulus values use native invariant number formatting. | Native default alias, indirect tristimulus, device, Indexed, Separation and DeviceN tests. Some upstream fixture tests remain deferred. |
| Inline images | Adapted filter-stage output limits and stop-filter reads, and native graphics dispatch now reaches `DrawImage` for ordinary inline images. The engine carries externally supplied color scope through tiling and Type3 streams. | Ordinary two-filter and stop-filter cases. A rendering test checks black pixels from a valid inline image and adjacent white background. |
| Renderer | Adapted the quality/bicubic downscaling hook for the 3.0 Skia drawer and retained its one-pass default sampling. The branch-specific upstream change rounds fractional page dimensions to the nearest pixel. Native minimum size of one pixel and maximum raster area checks are retained. | Native subclass hook, fractional page dimensions and existing rendering tests. Existing Skia soft-mask, composite, draw-state and stencil compositor differences remain deferred. |
| Signing examples | High similarity in signature reservation and certificate iteration. Doubled preferred capacity applies to internal/external and visual/nonvisual signing. CRL VRI creation follows the new upstream location while the pre-existing .NET hash approximation and incomplete recursive validation remain recorded. | Deterministic local certificate tests check CMS signatures and reservation size, including signed document revisions. The Java PKI/online matrices remain deferred. |

The 3.0 branch already has its own sampled-image storage checks from #981. The trunk-only changes to SampledImageReader were excluded here. The new Java test infrastructure is accounted for as deferred mappings, with existing native tests and the new ordinary regression checks covering the behavioral changes.

## Traceability and validation

- The relocated protected PDF is retained in the runtime corpus at its new upstream path. Its Git rename records identical content and the encryption classification uses the same basename.
- The canonical inventory maps 1,096 of 1,096 in-scope production paths. Existing full-file divergence is preserved for the Skia PageDrawer mapping and AddValidationInformation. The `delta_status` fields report the scoped upstream changes independently.
- The .NET 10 Release solution build passed with zero errors and existing warnings. The whole local suite passed 1,762 cases, with 13 existing skips and zero failures.
- After the separate 3.0 rounding change and inline-image rendering regression, the focused final build/test passed all 32 cases with zero failures or skips.
- The API surface gate against the exact 3.0 upstream revision passed with zero unreviewed differences and zero missing types. The existing ratchet and dispositions were retained.
- The full final suite and runtime parity are verified in PR CI.
