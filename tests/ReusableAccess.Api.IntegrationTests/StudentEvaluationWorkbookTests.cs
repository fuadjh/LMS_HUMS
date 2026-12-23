using System.IO.Compression;
using System.Xml.Linq;
using ReusableAccess.Api.Academics;
using ReusableAccess.Contracts;

namespace ReusableAccess.Api.IntegrationTests;

public sealed class StudentEvaluationWorkbookTests
{
    [Fact]
    public async Task ExportsAllPagesWithSharedWeightsAndLiteralStudentIdentifiers()
    {
        using var stream = new MemoryStream();
        var weights = new EvaluationWeights(20, 80, 10);
        var first = new LmsTableSlice<StudentEvaluationRow>(
            [new("=2+2", "00123", 10, [new("A", 20, true), new("B", null, false)]) { PublishedExamOutOfTwenty = 15.25m, PublishedExams = [new("آزمون اول", 15.25m, 20m)] }], 2, 1, 1);
        var pages = new List<int>();
        await StudentEvaluationWorkbook.Write(stream, first, page =>
        {
            pages.Add(page);
            return Task.FromResult(new LmsTableSlice<StudentEvaluationRow>([new("دانشجو", "00002", null, [])], 2, 2, 1));
        }, weights, CancellationToken.None);
        Assert.Equal(2, Assert.Single(pages));
        stream.Position = 0;
        using var zip = new ZipArchive(stream);
        using var sheet = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var xml = XDocument.Load(sheet);
        XNamespace main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XElement Cell(string address) => xml.Descendants(main + "c").Single(x => (string?)x.Attribute("r") == address);
        Assert.Equal("=2+2", Cell("A4").Value);
        Assert.Equal("inlineStr", (string?)Cell("A4").Attribute("t"));
        Assert.Equal("00123", Cell("B4").Value);
        Assert.Equal(15.25m, (decimal)Cell("F4").Element(main + "v")!);
        Assert.Null(Cell("F5").Element(main + "v"));
        Assert.Equal(18m, (decimal)Cell("G4").Element(main + "v")!);
        Assert.Null(Cell("G5").Element(main + "v"));
        Assert.Equal("آزمون اول: 15.25 / 20", Cell("H4").Value);
        Assert.Equal("A3:H5", (string?)xml.Descendants(main + "autoFilter").Single().Attribute("ref"));
        Assert.Empty(xml.Descendants(main + "f"));
    }

    [Fact]
    public void MissingCriterionIsNotZeroAndQuizIsNotConnected()
    {
        Assert.Equal(12m, new EvaluationWeights(10, 80, 99).Calculate(12, null));
        Assert.Equal(0m, new EvaluationWeights(10, 80, 0).Calculate(0, null));
        Assert.Null(new EvaluationWeights(0, null, 100).Calculate(20, 20));
        Assert.False(new EvaluationWeights(101, 0, 0).IsValid);
    }
}
