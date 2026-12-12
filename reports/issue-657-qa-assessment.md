# Role maps and portable collections

[Issue #657](https://github.com/erikbra/pdfbox-net/issues/657) tracks two open Apache proposals.
Checked against [PDFBox trunk at 219aa3e7](https://github.com/apache/pdfbox/tree/219aa3e7d37ed3ac59bb857e78633664e5d19284) on 2026-12-12. No public API changes.

## Role maps

[PDFBOX-4414](https://issues.apache.org/jira/browse/PDFBOX-4414) remains open.
[Java](https://github.com/apache/pdfbox/blob/219aa3e7d37ed3ac59bb857e78633664e5d19284/pdfbox/src/main/java/org/apache/pdfbox/pdmodel/documentinterchange/logicalstructure/PDStructureTreeRoot.java#L176-L203)
and [C#](../src/PdfBox.Net/PDModel/DocumentInterchange/LogicalStructure/PDStructureTreeRoot.cs#L140-L183)
read object-valued maps and write string-valued maps as PDF names. Both return a detached empty map when
`/RoleMap` is absent. For an existing dictionary Java uses a backed `COSDictionaryMap`.
C# always returns a snapshot. Call `SetRoleMap` to persist edits in C#. An empty map removes the entry
in C# and writes an empty dictionary in Java.

[PDAttributeObjectTest](../tests/PdfBox.Net.Tests/PDAttributeObjectTest.cs) records these .NET behaviors
and covers indirect names, strings and name serialization. Revisit map types, mutation and empty-map
semantics together when Apache accepts the cleanup. No upstream cleanup test exists yet.

## Portable collections

[PDFBOX-5172](https://issues.apache.org/jira/browse/PDFBOX-5172) still proposes `PDCollection`,
`PDCollectionField`, `PDCollectionSort` and `PDCollectionItem`. Defer these public types until
Apache provides signatures and tests to port. The [Java example](https://github.com/apache/pdfbox/blob/219aa3e7d37ed3ac59bb857e78633664e5d19284/examples/src/main/java/org/apache/pdfbox/examples/pdmodel/CreatePortableCollection.java)
and [C# example](../src/PdfBox.Net.Examples/PDModel/CreatePortableCollection.cs) build the collection
with COS dictionaries. The port now includes the page text, three schema fields, details view,
filename sort and both file specifications’ `/CI` records. It preserves Java’s string `"true"` for
`/Sort/A`. The catalog cast and `COSName.GetPDFName` calls adapt existing .NET types.

[TestEmbeddedFiles](../tests/PdfBox.Net.Examples.Tests/PDModel/TestEmbeddedFiles.cs) covers the
[upstream extraction test](https://github.com/apache/pdfbox/blob/219aa3e7d37ed3ac59bb857e78633664e5d19284/examples/src/test/java/org/apache/pdfbox/examples/pdmodel/TestEmbeddedFiles.java)
and checks the dictionaries after reload. Both example tests and all 19 attribute tests passed in Release.
The Java example and test are unchanged since their recorded revision `eeb5d611`.
The [traceability report](traceability-parity-report.json) now includes the missing example test row.
