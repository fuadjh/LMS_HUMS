using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using MediatR;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;

namespace ReusableAccess.Api.Academics;

internal static class StudentEvaluationWorkbook
{
    private const string Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const int BatchSize = 100;
    private const int MaxStudents = 1_048_573; // XLSX sheet limit minus three header rows.
    private const string Mime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    internal static async Task<IResult> Download(Guid id, string? search, EvaluationWeights weights, ISender sender, HttpContext http, CancellationToken ct)
    {
        http.Response.Headers.CacheControl = "private, no-store";
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        // Same per-offering authorization and data projection as the preview; never read drafts or media.
        Task<LmsTableSlice<StudentEvaluationRow>> Load(int page) => sender.Send(new GetStudentEvaluationQuery(id, new(page, BatchSize), search), ct);
        var first = await Load(1);
        if (!weights.IsValid) return Results.BadRequest(new { message = "وزن‌ها باید بین صفر و صد باشند." });
        if (first.Total > MaxStudents) return Results.BadRequest(new { message = "برای خروجی Excel فیلتر محدودتری انتخاب کنید." });
        using var output = new MemoryStream();
        await Write(output, first, Load, weights, ct);
        return Results.File(output.ToArray(), Mime, $"student-evaluation-{id:N}.xlsx");
    }

    internal static async Task Write(Stream output, LmsTableSlice<StudentEvaluationRow> first,
        Func<int, Task<LmsTableSlice<StudentEvaluationRow>>> next, EvaluationWeights weights, CancellationToken ct)
    {
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        Part(zip, "[Content_Types].xml", """
            <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
              <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
              <Default Extension="xml" ContentType="application/xml"/>
              <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
              <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
            </Types>
            """);
        Part(zip, "_rels/.rels", """
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
            </Relationships>
            """);
        Part(zip, "xl/workbook.xml", """
            <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
              <bookViews><workbookView/></bookViews>
              <sheets><sheet name="ارزیابی دانشجویان" sheetId="1" r:id="rId1"/></sheets>
            </workbook>
            """);
        Part(zip, "xl/_rels/workbook.xml.rels", """
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
            </Relationships>
            """);
        using var sheet = zip.CreateEntry("xl/worksheets/sheet1.xml").Open();
        using var w = XmlWriter.Create(sheet, new XmlWriterSettings { Encoding = new UTF8Encoding(false) });
        void Start(string name) => w.WriteStartElement(name, Spreadsheet);
        void Attr(string name, string value) => w.WriteAttributeString(name, value);
        void AttrInt(string name, int value) => Attr(name, value.ToString(CultureInfo.InvariantCulture));
        var row = 0;
        void Row() { Start("row"); AttrInt("r", ++row); }
        void Cell(int index, string? text, decimal? number = null)
        {
            Start("c"); Attr("r", $"{(char)('A' + index)}{row.ToString(CultureInfo.InvariantCulture)}");
            if (text is not null)
            {
                Attr("t", "inlineStr"); Start("is"); Start("t");
                w.WriteAttributeString("xml", "space", "http://www.w3.org/XML/1998/namespace", "preserve");
                w.WriteString(CellText(text)); w.WriteEndElement(); w.WriteEndElement();
            }
            else if (number is { } n) w.WriteElementString("v", Spreadsheet, n.ToString(CultureInfo.InvariantCulture));
            w.WriteEndElement();
        }
        Start("worksheet"); Start("sheetViews"); Start("sheetView"); Attr("workbookViewId", "0"); Attr("rightToLeft", "1");
        Start("pane"); Attr("ySplit", "3"); Attr("topLeftCell", "A4"); Attr("activePane", "bottomLeft"); Attr("state", "frozen");
        w.WriteEndElement(); w.WriteEndElement(); w.WriteEndElement();
        Start("cols");
        for (var col = 1; col <= 8; col++)
        {
            Start("col"); AttrInt("min", col); AttrInt("max", col); AttrInt("width", col is 1 or 8 ? 43 : 24); Attr("customWidth", "1"); w.WriteEndElement();
        }
        w.WriteEndElement(); Start("sheetData");
        Row(); Cell(0, "پیش‌نمایش؛ نه نمرهٔ رسمی"); Cell(1, "وزن محتوا"); Cell(2, null, weights.Content); Cell(3, "وزن تکلیف"); Cell(4, null, weights.Assignment); Cell(5, "وزن آزمون"); Cell(6, null, weights.Quiz); w.WriteEndElement();
        Row(); Cell(0, "خانهٔ خالی یعنی فاقد داده؛ آزمون و حضور آنلاین در نتیجه لحاظ نمی‌شوند."); w.WriteEndElement();
        Row(); string[] labels = ["نام دانشجو", "شمارهٔ دانشجویی", "تکالیف از ۲۰", "محتوا از ۲۰", "حضور آنلاین", "میانگین آزمون‌های منتشرشده از ۲۰", "نتیجه از ۲۰", "ریز نمرات منتشرشدهٔ آزمون"];
        for (var i = 0; i < labels.Length; i++) Cell(i, labels[i]);
        w.WriteEndElement();
        var slice = first;
        var last = Math.Max(1, (int)Math.Ceiling((double)first.Total / Math.Max(1, first.Size)));
        for (var page = 1; page <= last; page++)
        {
            if (page != 1) slice = await next(page);
            if (slice.Page != page) break; // Paging may clamp if the roster shrank during export.
            foreach (var item in slice.Rows)
            {
                ct.ThrowIfCancellationRequested();
                var task = item.Tasks.Select(t => t.Score).Average();
                Row(); Cell(0, item.Name); Cell(1, item.Number); Cell(2, null, task); Cell(3, null, item.Content);
                Cell(4, "فاقد داده"); Cell(5, null, item.PublishedExamOutOfTwenty); Cell(6, null, weights.Calculate(item.Content, task));
                Cell(7, item.PublishedExams.Length == 0 ? null : string.Join(" · ", item.PublishedExams.Select(e =>
                    FormattableString.Invariant($"{e.Title}: {e.Score} / {e.Scale}"))));
                w.WriteEndElement();
            }
        }
        w.WriteEndElement(); Start("autoFilter"); Attr("ref", $"A3:H{row.ToString(CultureInfo.InvariantCulture)}"); w.WriteEndElement();
        w.WriteEndElement();
    }

    private static void Part(ZipArchive zip, string name, string body)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(body);
    }

    private static string CellText(string value)
    {
        var clean = new StringBuilder(value.Length);
        foreach (var rune in value.EnumerateRunes())
        {
            if (clean.Length + rune.Utf16SequenceLength > 32767) break;
            if (rune.Value > char.MaxValue || XmlConvert.IsXmlChar((char)rune.Value)) clean.Append(rune.ToString());
        }
        return clean.ToString();
    }
}
