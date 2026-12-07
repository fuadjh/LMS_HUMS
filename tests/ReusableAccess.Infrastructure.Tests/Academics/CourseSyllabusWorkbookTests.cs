using System.IO.Compression;
using System.Xml.Linq;
using ReusableAccess.Infrastructure.Academics;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed class CourseSyllabusWorkbookTests
{
    private static string Sample => Path.Combine(AppContext.BaseDirectory, "Anatomy-Syllabus.xlsx");

    [Fact]
    public void Anatomy_preserves_code_hours_and_outline()
    {
        using var stream = File.OpenRead(Sample);
        var preview = CourseSyllabusWorkbook.Read(stream, "۰۱", default);
        Assert.Empty(preview.Issues);
        var doc = Assert.IsType<ReusableAccess.Contracts.SyllabusDocument>(preview.Document);
        Assert.Equal(1.5m, doc.Metadata.TheoryCredits);
        Assert.Equal(.5m, doc.Metadata.PracticeCredits);
        Assert.Equal(26, doc.Metadata.TheoryHours);
        Assert.Equal(17, doc.Metadata.PracticeHours);
        Assert.Equal(99, doc.Topics.Length);
        Assert.Contains(doc.Topics, t => t.ParentId == "resp" && t.Title == "حنجره");
        Assert.All(doc.Topics, t => Assert.Null(t.Hours));
    }

    [Fact]
    public void Do_not_equate_leading_zero_codes()
    {
        using var stream = File.OpenRead(Sample);
        var preview = CourseSyllabusWorkbook.Read(stream, "1", default);
        Assert.Null(preview.Document);
        Assert.Contains(preview.Issues, x => x.Sheet == "مشخصات" && x.Row == 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reject_formula_and_cyclic_parent(bool formula)
    {
        using var bytes = new MemoryStream();
        using (var file = File.OpenRead(Sample)) file.CopyTo(bytes);
        bytes.Position = 0;
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Update, leaveOpen: true))
        {
            const string path = "xl/worksheets/sheet2.xml";
            XDocument xml;
            var entry = zip.GetEntry(path)!;
            using (var stream = entry.Open()) xml = XDocument.Load(stream);
            XNamespace x = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var row = xml.Descendants(x + "row").Single(r => (string?)r.Attribute("r") == "2");
            if (formula) row.Elements(x + "c").Single(c => (string?)c.Attribute("r") == "E2").Add(new XElement(x + "f", "1+1"));
            else
            {
                row.Elements(x + "c").FirstOrDefault(c => (string?)c.Attribute("r") == "B2")?.Remove();
                row.Add(new XElement(x + "c", new XAttribute("r", "B2"), new XAttribute("t", "inlineStr"),
                    new XElement(x + "is", new XElement(x + "t", "intro-01"))));
            }
            entry.Delete();
            using var replacement = zip.CreateEntry(path).Open(); xml.Save(replacement);
        }
        bytes.Position = 0;
        var preview = CourseSyllabusWorkbook.Read(bytes, "01", default);
        Assert.Null(preview.Document);
        Assert.Contains(preview.Issues, x => x.Sheet == "سرفصل‌ها" && x.Row == 2 && x.Message.Contains(formula ? "فرمول" : "حلقه"));
    }
}
