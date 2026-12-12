using System.Buffers.Binary;
using System.Text;
using PdfBox.Net.COS;
using PdfBox.Net.IO;
using PdfBox.Net.PDModel;

namespace PdfBox.Net.Tests;

public class IncrementalXrefRecoveryTest
{
    public enum Damage
    {
        UnindexedBlankField,
        OversizedObjectNumber,
        UnindexedBlankFieldWithInRangeError
    }

    [Theory]
    [InlineData(false, Damage.UnindexedBlankField)]
    [InlineData(true, Damage.UnindexedBlankField)]
    [InlineData(false, Damage.OversizedObjectNumber)]
    [InlineData(true, Damage.OversizedObjectNumber)]
    [InlineData(false, Damage.UnindexedBlankFieldWithInRangeError)]
    [InlineData(true, Damage.UnindexedBlankFieldWithInRangeError)]
    public void BrokenUnrelatedOffsetPreservesIndexedFieldUpdate(bool readOnly, Damage damage)
    {
        byte[] pdf = BuildIncrementalForm(damage, out long fieldOffset);
        using PDDocument document = readOnly
            ? Loader.LoadPDFReadOnly(new RandomAccessReadBuffer(pdf), cancellationToken: TestContext.Current.CancellationToken)
            : Loader.LoadPDF(pdf);

        Assert.Equal(1, document.GetNumberOfPages());
        Assert.Equal(fieldOffset, document.GetDocument().GetXrefTable()[new COSObjectKey(4, 0)]);
        Assert.Equal("Ada", document.GetDocumentCatalog().GetAcroForm(null)?.GetField("name")?.GetValueAsString());
        if (damage == Damage.UnindexedBlankFieldWithInRangeError)
        {
            Assert.Equal("Recovered", document.GetDocumentInformation().GetTitle());
        }
    }

    // PDFBOX-6201. Only the middle revision indexes a nonempty value for field 4.
    private static byte[] BuildIncrementalForm(Damage damage, out long fieldOffset)
    {
        using MemoryStream pdf = new();
        void Write(string text) => pdf.Write(Encoding.ASCII.GetBytes(text));

        long AddObject(long number, string dictionary)
        {
            long offset = pdf.Position;
            Write($"{number} 0 obj\n<< {dictionary} >>\nendobj\n");
            return offset;
        }

        long AddXref(int number, string index, string trailer, params long[] offsets)
        {
            long start = pdf.Position;
            Write($"{number} 0 obj\n<< /Type /XRef /Size {number + 1} /Root 1 0 R {trailer} " +
                  $"/Index [{index}] /W [1 4 2] /Length {7 * (offsets.Length + 1)} >>\nstream\n");
            Span<byte> entry = stackalloc byte[7];
            foreach (long offset in offsets.Append(start))
            {
                entry[0] = (byte)(offset == 0 ? 0 : 1);
                BinaryPrimitives.WriteUInt32BigEndian(entry[1..], checked((uint)offset));
                BinaryPrimitives.WriteUInt16BigEndian(entry[5..], offset == 0 ? ushort.MaxValue : (ushort)0);
                pdf.Write(entry);
            }
            Write($"\nendstream\nendobj\nstartxref\n{start}\n%%EOF\n");
            return start;
        }

        Write("%PDF-1.5\n");
        long catalog = AddObject(1, "/Type /Catalog /Pages 2 0 R /AcroForm << /Fields [4 0 R] >>");
        long pages = AddObject(2, "/Type /Pages /Count 1 /Kids [3 0 R]");
        long page = AddObject(3, "/Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Annots [4 0 R]");
        const string field = "/Type /Annot /Subtype /Widget /Rect [0 0 90 20] /FT /Tx /T (name)";
        long blank = AddObject(4, field);
        long original = AddXref(5, "0 6", "", 0, catalog, pages, page, blank);

        fieldOffset = AddObject(4, field + " /V (Ada)");
        long update = AddXref(6, "4 1 6 1", $"/Prev {original}", fieldOffset);

        // These physical objects are deliberately absent from the last xref stream.
        if (damage == Damage.OversizedObjectNumber)
        {
            AddObject(123456789012345, "/Unused true");
        }
        else
        {
            AddObject(4, field);
        }
        AddObject(7, "/Title (Recovered)");
        long badOffset = damage == Damage.UnindexedBlankFieldWithInRangeError ? 1 : 999999;
        AddXref(8, "7 2", $"/Prev {update} /Info 7 0 R", badOffset);
        return pdf.ToArray();
    }
}
