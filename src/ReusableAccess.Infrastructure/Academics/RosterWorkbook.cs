using System.Globalization;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using ReusableAccess.Contracts;

namespace ReusableAccess.Infrastructure.Academics;

internal static class RosterWorkbook
{
    private const int MaxRows = 500;
    private const int MaxUncompressed = 20_000_000;
    private static readonly XNamespace X = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    internal sealed record Row(int Line, ProfileEdit Input, string? Error);

    internal sealed record RawRow(int Line, string[] Values, string? Error);
    internal static Row[] Read(Stream stream, bool student, Guid scope)
    {
        var header = student ? new[] { "national_id", "first_name", "last_name", "organization_code", "email", "mobile", "student_number" }
            : new[] { "national_id", "first_name", "last_name", "organization_code", "email", "mobile", "classification", "cv_url" };
        return ReadRaw(stream, header, student ? [0, 5, 6] : [0, 5], false).Select(row =>
        {
            var v = row.Values;
            return new Row(row.Line, new ProfileEdit(v[0], scope, v[1], v[2], v[3], v[4], v[5],
                StudentNumber: student ? v[6] : null, Classification: student ? null : v[6], CvUrl: student ? null : v[7]), row.Error);
        }).ToArray();
    }

    // Read only the first worksheet of the supplied template; never evaluate formulas or relationships.
    internal static RawRow[] ReadRaw(Stream stream, string[] expected, int[] textColumns, bool strict, int maxCellLength = 750)
    {
        try
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            if (archive.Entries.Count is 0 or > 128 || archive.Entries.Sum(x => x.Length) > MaxUncompressed ||
                archive.Entries.Select(z => z.FullName).Distinct(StringComparer.Ordinal).Count() != archive.Entries.Count)
                throw LmsError.Invalid("ساختار یا حجم بازشدهٔ فایل Excel مجاز نیست.");
            var shared = Load(archive, "xl/sharedStrings.xml", false)?.Root?.Elements(X + "si").Select(Flatten).ToArray() ?? [];
            var body = Load(archive, "xl/worksheets/sheet1.xml", true)?.Root?.Element(X + "sheetData")
                ?? throw LmsError.Invalid("برگهٔ اول قالب پیدا نشد.");
            var rows = body.Elements(X + "row").ToArray();
            if (rows.Length is < 2 or > MaxRows + 1) throw LmsError.Invalid("فایل باید ۱ تا ۵۰۰ ردیف داده داشته باشد.");
            var header = Cells(rows[0], shared, expected.Length, textColumns, strict);
            if (header.Error is not null || !header.Values.SequenceEqual(expected, StringComparer.OrdinalIgnoreCase))
                throw LmsError.Invalid("ستون‌ها مطابق قالب همراه پروژه نیستند؛ برگهٔ اول را بررسی کنید.");
            var entries = new List<RawRow>();
            var used = new HashSet<int>();
            foreach (var (row, index) in rows.Skip(1).Select((r, i) => (r, i)))
            {
                var (v, error) = Cells(row, shared, expected.Length, textColumns, strict, maxCellLength);
                if (error is null && v.All(string.IsNullOrWhiteSpace)) continue;
                var line = int.TryParse(row.Attribute("r")?.Value, out var n) && n is >= 2 and <= 1048576 ? n : index + 2;
                if (!used.Add(line)) throw LmsError.Invalid("شمارهٔ ردیف تکراری است.");
                entries.Add(new(line, v, error));
            }
            if (entries.Count == 0) throw LmsError.Invalid("فایل داده‌ای ندارد.");
            return entries.ToArray();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or XmlException or OverflowException)
        { throw LmsError.Invalid("فایل XLSX ناقص یا نامعتبر است."); }
    }
    internal sealed record Sheet(string Name, string[] Headers, int[] TextColumns);

    // Resolve required sheets by exact name and internal workbook relationships, never by supplied formulas or external links.
    internal static Dictionary<string, RawRow[]> ReadSyllabus(Stream stream, Sheet[] sheets)
    {
        try
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            if (archive.Entries.Count is 0 or > 128 || archive.Entries.Sum(x => x.Length) > MaxUncompressed ||
                archive.Entries.Select(e => e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != archive.Entries.Count)
                throw LmsError.Invalid("ساختار یا حجم بازشدهٔ فایل Excel مجاز نیست.");
            var shared = Load(archive, "xl/sharedStrings.xml", false)?.Root?.Elements(X + "si").Select(Flatten).ToArray() ?? [];
            XNamespace office = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            XNamespace pkg = "http://schemas.openxmlformats.org/package/2006/relationships";
            var book = Load(archive, "xl/workbook.xml", true)?.Root?.Element(X + "sheets")?.Elements(X + "sheet").ToArray() ?? [];
            var rels = Load(archive, "xl/_rels/workbook.xml.rels", true)?.Root?.Elements(pkg + "Relationship").ToArray() ?? [];
            var result = new Dictionary<string, RawRow[]>(StringComparer.Ordinal);
            var usedFiles = new HashSet<string>(StringComparer.Ordinal);
            foreach (var spec in sheets)
            {
                var matches = book.Where(s => (string?)s.Attribute("name") == spec.Name).ToArray();
                var id = matches.Length == 1 ? (string?)matches[0].Attribute(office + "id") : null;
                var rel = rels.Where(r => id is not null && (string?)r.Attribute("Id") == id).ToArray();
                if (rel.Length != 1 || (string?)rel[0].Attribute("Type") != office.NamespaceName + "/worksheet" || rel[0].Attribute("TargetMode") is not null)
                    throw LmsError.Invalid($"برگهٔ «{spec.Name}» مطابق قالب نیست.");
                var target = (string?)rel[0].Attribute("Target") ?? "";
                target = target.StartsWith('/') ? target[1..] : "xl/" + target;
                if (!System.Text.RegularExpressions.Regex.IsMatch(target, @"\Axl/worksheets/sheet[0-9]+\.xml\z") || !usedFiles.Add(target))
                    throw LmsError.Invalid("مسیر داخلی برگهٔ اکسل معتبر نیست.");
                var rows = Load(archive, target, true)?.Root?.Element(X + "sheetData")?.Elements(X + "row").ToArray() ?? [];
                if (rows.Length is < 1 or > MaxRows + 1)
                    throw LmsError.Invalid($"برگهٔ «{spec.Name}» باید سرستون و حداکثر ۵۰۰ ردیف داده داشته باشد.");
                var header = Cells(rows[0], shared, spec.Headers.Length, spec.TextColumns, true, 2000);
                if (header.Error is not null || !header.Values.SequenceEqual(spec.Headers, StringComparer.Ordinal))
                    throw LmsError.Invalid($"سرستون‌های «{spec.Name}» را مطابق قالب نگه دارید.");
                var list = new List<RawRow>();
                var seen = new HashSet<int>();
                for (var i = 1; i < rows.Length; i++)
                {
                    var (values, error) = Cells(rows[i], shared, spec.Headers.Length, spec.TextColumns, true, 2000);
                    if (spec.Name == "مشخصات" && values[0] == "course_code")
                        (values, error) = Cells(rows[i], shared, spec.Headers.Length, [0, 1], true, 2000);
                    if (error is null && values.All(string.IsNullOrWhiteSpace)) continue;
                    var line = int.TryParse((string?)rows[i].Attribute("r"), out var n) && n is >= 2 and <= 1048576 ? n : i + 1;
                    if (!seen.Add(line)) throw LmsError.Invalid($"شمارهٔ ردیف در برگهٔ «{spec.Name}» تکراری است.");
                    list.Add(new(line, values, error));
                }
                result.Add(spec.Name, list.ToArray());
            }
            return result;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or XmlException or OverflowException)
        { throw LmsError.Invalid("فایل XLSX ناقص یا نامعتبر است."); }
    }

    private static (string[] Values, string? Error) Cells(XElement row, string[] shared, int count, int[] textColumns, bool strict, int maxLength = 750)
    {
        var result = Enumerable.Repeat("", count).ToArray();
        string? error = null;
        var seen = new HashSet<int>();
        foreach (var cell in row.Elements(X + "c"))
        {
            var address = cell.Attribute("r")?.Value ?? "";
            if (address.Length < 2 || address[1] is < '0' or > '9' || address[0] < 'A' || address[0] >= 'A' + count)
            {
                if (strict && (cell.Element(X + "f") is not null || cell.Element(X + "v") is not null || cell.Element(X + "is") is not null))
                    error = "سلول خارج از ستون‌های قالب وجود دارد.";
                continue;
            }
            var column = address[0] - 'A';
            if (!seen.Add(column)) { error = "سلول تکراری در ردیف وجود دارد."; continue; }
            if (cell.Element(X + "f") is not null) { error = "استفاده از فرمول مجاز نیست."; continue; }
            var kind = cell.Attribute("t")?.Value ?? "n";
            var raw = cell.Element(X + "v")?.Value ?? "";
            if (kind == "s")
            {
                if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || index >= shared.Length)
                { error = "رشتهٔ اشتراکی Excel نامعتبر است."; continue; }
                raw = shared[index];
            }
            else if (kind == "inlineStr") raw = cell.Element(X + "is") is { } content ? Flatten(content) : "";
            else if (raw.Length != 0 && (kind is not ("n" or "str") || kind == "n" && textColumns.Contains(column)))
            { error = "ستون‌های شناسه و کد را به صورت متن وارد کنید تا صفر آغازین حذف نشود."; continue; }
            if (raw.Length > maxLength) { error = "طول مقدار سلول بیش از حد مجاز است."; continue; }
            result[column] = raw.Trim();
        }
        return (result, error);
    }
    private static string Flatten(XElement e) => string.Concat(e.Descendants(X + "t").Select(x => x.Value));
    private static XDocument? Load(ZipArchive archive, string name, bool required)
    {
        var entry = archive.GetEntry(name);
        if (entry is null) return required ? throw LmsError.Invalid("فایل با قالب XLSX سازگار نیست.") : null;
        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4_000_000 });
        return XDocument.Load(reader);
    }
}
