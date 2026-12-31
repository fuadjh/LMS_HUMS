using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using ReusableAccess.Contracts;

namespace ReusableAccess.Infrastructure.Academics;

internal static class ExamBankWorkbook
{
    internal const int PartSize = 40;
    private const string Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly string[] Header = ["title", "stem", "topic", "level", "key", "option_count",
        ..Enumerable.Range(1,12).Select(i => $"option_{i}"), "scenario_title", "scenario", "group", "group_size", "weight", "penalty", "bloom", "source"];

    internal static RosterWorkbook.RawRow[] Import(byte[]? data)
    {
        if (data is not { Length: > 0 and <= ExamDesignRules.MaxFile }) throw LmsError.Invalid("حجم فایل XLSX باید حداکثر ۲ مگابایت باشد.");
        using var stream = new MemoryStream(data, writable: false);
        return RosterWorkbook.ReadRaw(stream, Header, [0,1,2,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,25], true, 20_000);
    }
    internal static ExamDesignQuestion Question(RosterWorkbook.RawRow row)
    {
        if (row.Error is not null) throw LmsError.Invalid(row.Error);
        var v = row.Values;
        int? Number(int i) => v[i].Length == 0 ? null : int.Parse(v[i], NumberStyles.Integer, CultureInfo.InvariantCulture);
        decimal? DecimalAt(int i) => v[i].Length == 0 ? null : decimal.Parse(v[i], NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        string? Text(int i) => v[i].Length == 0 ? null : v[i];
        var n = Number(5);
        if (n is not int count || count is < 4 or > 12 || v.Skip(6 + count).Take(12 - count).Any(x => x.Length != 0))
            throw LmsError.Invalid("تعداد گزینه‌ها یا ستون‌های گزینه معتبر نیست.");
        var group = Text(20) is { } token ? Guid.Parse(token) : (Guid?)null;
        var size = Number(21);
        if (group == Guid.Empty || group.HasValue != size.HasValue || (size is < 1 or > ExamDesignRules.MaxItems)) throw LmsError.Invalid("گروه سناریو معتبر نیست.");
        return new()
        {
            Id = Guid.NewGuid(), OriginalNumber = row.Line, Title = Text(0), Stem = v[1], Topic = Text(2), Level = (ExamDesignLevel?)Number(3), Key = Number(4),
            Options = Enumerable.Range(6, count).Select(Text).ToArray(), ScenarioTitle = Text(18), Scenario = Text(19),
            KeepScenarioTogether = group.HasValue, BankCluster = group, ClusterSize = size,
            Weight = DecimalAt(22), Penalty = DecimalAt(23), Bloom = (ExamDesignBloom?)Number(24), Source = Text(25)
        };
    }

    internal static byte[] Export(IEnumerable<ExamDesignQuestion> questions, CancellationToken ct)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            void Part(string name, string content)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
                writer.Write(content);
            }
            Part("[Content_Types].xml", """
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>
                """);
            Part("_rels/.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>
                """);
            Part("xl/workbook.xml", """
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Bank" sheetId="1" r:id="rId1"/></sheets></workbook>
                """);
            Part("xl/_rels/workbook.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/></Relationships>
                """);
            using var body = new MemoryStream();
            using (var xml = XmlWriter.Create(body, new XmlWriterSettings { Encoding = new UTF8Encoding(false) }))
            {
                int line = 0;
                void Row(string?[] cells)
                {
                    ct.ThrowIfCancellationRequested();
                    var rowNo = (++line).ToString(CultureInfo.InvariantCulture);
                    xml.WriteStartElement("row", Ns); xml.WriteAttributeString("r", rowNo);
                    for (int i = 0; i < cells.Length; i++)
                    {
                        if (string.IsNullOrEmpty(cells[i])) continue;
                        xml.WriteStartElement("c", Ns); xml.WriteAttributeString("r", $"{(char)('A' + i)}{rowNo}"); xml.WriteAttributeString("t", "inlineStr");
                        xml.WriteStartElement("is", Ns); xml.WriteElementString("t", Ns, cells[i]); xml.WriteEndElement(); xml.WriteEndElement();
                    }
                    xml.WriteEndElement();
                }
                static string? F(object? x) => x is null ? null : Convert.ToString(x, CultureInfo.InvariantCulture);
                xml.WriteStartElement("worksheet", Ns); xml.WriteStartElement("sheetData", Ns);
                Row(Header);
                foreach (var q in questions)
                    Row([q.Title,q.Stem,q.Topic,F((int?)q.Level),F(q.Key),F(q.Options.Length),
                        ..Enumerable.Range(0,12).Select(i => i < q.Options.Length ? q.Options[i] : null),q.ScenarioTitle,q.Scenario,
                        q.KeepScenarioTogether ? q.BankCluster?.ToString("D") : null,q.KeepScenarioTogether ? F(q.ClusterSize) : null,
                        F(q.Weight),F(q.Penalty),F((int?)q.Bloom),q.Source]);
                xml.WriteEndElement(); xml.WriteEndElement();
            }
            if (body.Length > 4_000_000) throw LmsError.Conflict("حجم این بخش برای خروجی رفت‌وبرگشت Excel بیش از حد مجاز است.");
            using var sheet = zip.CreateEntry("xl/worksheets/sheet1.xml").Open();
            body.Position = 0; body.CopyTo(sheet);
        }
        if (stream.Length > ExamDesignRules.MaxFile) throw LmsError.Conflict("حجم Excel خروجی بیش از حد مجاز ورود است.");
        return stream.ToArray();
    }
}
