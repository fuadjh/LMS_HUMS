using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
using ReusableAccess.Contracts;

namespace ReusableAccess.Infrastructure.Academics;

// Structural text profile of the supplied template, not the CKEditor generic import path.
internal static class ExamWordReader
{
    internal const int MaxBytes = 2 * 1024 * 1024;
    private const int MaxTables = 200;
    private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace Ct = "http://schemas.openxmlformats.org/package/2006/content-types";
    private const string MainPart = "word/document.xml";
    private const string MainType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";
    private const string BlankTitle = "محل درج نام درس یا آزمون";
    private const string BlankStem = "محل درج متن یا تنه سوال";
    private static readonly string[] BlankChoices = ["محل درج گزینه اول (گزینه صحیح را با زدن علامت * در خانه سمت راست شماره گزینه مشخص نمایید)",
        "محل درج گزینه دوم", "محل درج گزینه سوم", "محل درج گزینه چهارم"];
    private static readonly HashSet<XName> RunChildren = [W+"rPr",W+"t",W+"br",W+"cr",W+"tab",W+"lastRenderedPageBreak"];

    internal sealed record Parsed(ExamWordPreview Preview, List<ExamQuestionEdit> Questions);
    internal static Parsed Inspect(byte[]? data, CancellationToken ct)
    {
        if (data is not { Length: > 0 and <= MaxBytes }) throw LmsError.Invalid("فایل DOCX حداکثر ۲ مگابایت باشد.");
        try
        {
            using var ms = new MemoryStream(data,false);
            using var zip = new ZipArchive(ms,ZipArchiveMode.Read);
            if (zip.Entries.Count > 400 || zip.Entries.Select(x => x.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != zip.Entries.Count ||
                zip.Entries.Sum(x => x.Length) > 32L * 1024 * 1024) throw new FormatException();
            var types = Load(zip.GetEntry("[Content_Types].xml"),262_144);
            if (types.Name != Ct+"Types" || !types.Elements(Ct+"Override").Any(x =>
                    (string?)x.Attribute("PartName") == "/"+MainPart && (string?)x.Attribute("ContentType") == MainType) ||
                zip.Entries.Any(x => x.FullName.EndsWith("vbaProject.bin",StringComparison.OrdinalIgnoreCase)))
                throw new FormatException();
            var main = Load(zip.GetEntry(MainPart),6 * 1024 * 1024);
            if (main.Name != W+"document" || main.Element(W+"body") is not { } body) throw new FormatException();
            var rows = new List<ExamWordRow>(); var items = new List<ExamQuestionEdit>(); var used = new HashSet<int>();
            bool gap = true, unexpected = false;
            foreach (var node in body.Elements())
            {
                ct.ThrowIfCancellationRequested();
                if (node.Name == W+"p")
                {
                    if (node.Elements().All(x => x.Name == W+"pPr" || x.Name == W+"proofErr" ||
                        (x.Name == W+"r" && x.Elements().All(r => RunChildren.Contains(r.Name)))) &&
                        string.IsNullOrWhiteSpace(Raw(node))) gap = true;
                    continue;
                }
                if (node.Name != W+"tbl") { unexpected |= node.Name != W+"sectPr"; continue; }
                if (rows.Count >= MaxTables) throw LmsError.Invalid("حداکثر ۲۰۰ جدول در هر بار ورود مجاز است.");
                int? number = null; var ordinal = rows.Count+1;
                try
                {
                    var (id,q) = ReadTable(node); number = id;
                    if (!used.Add(id)) throw Fault("شمارهٔ سؤال تکراری است.");
                    if (!gap) throw Fault("پیش از این جدول، پاراگراف خالیِ جداکننده نیست.");
                    if (q is null) rows.Add(new(ordinal,id,"placeholder",null,null));
                    else
                    {
                        items.Add(q);
                        rows.Add(new(ordinal,id,"valid",q.Title is null ? "عنوان درس/آزمون تعیین نشده است؛ مقصد بانک همان درس انتخابی شماست." : null,
                            q.Stem.Length > 140 ? q.Stem[..140] + "…" : q.Stem));
                    }
                }
                catch (FormatException ex) { rows.Add(new(ordinal,number,"invalid",ex.Message,null)); }
                gap = false;
            }
            if (rows.Count == 0 || unexpected)
                rows.Add(new(0,null,"invalid",unexpected ? "ساختار غیرمنتظره در بدنهٔ سند وجود دارد." : "جدول سؤال پیدا نشد.",null));
            return new(new(Convert.ToHexString(SHA256.HashData(data)),rows.ToArray(),items.Count,rows.Count(x => x.Status == "placeholder"),
                items.Count > 0 && !rows.Any(x => x.Status == "invalid")),items);
        }
        catch (Exception ex) when (ex is FormatException or IOException or InvalidDataException or XmlException or NotSupportedException or OverflowException)
        { throw LmsError.Invalid("بستهٔ Word قابل خواندن نیست یا با الگوی مجاز سازگار نیست."); }
    }
    private static XElement Load(ZipArchiveEntry? part, int limit)
    {
        if (part is null || part.Length <= 0 || part.Length > limit) throw new FormatException();
        using var input = part.Open();
        using var xml = XmlReader.Create(input,new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = limit });
        return XElement.Load(xml,LoadOptions.PreserveWhitespace);
    }
    private static (int,ExamQuestionEdit?) ReadTable(XElement table)
    {
        var bidi = table.Element(W+"tblPr")?.Element(W+"bidiVisual");
        if (bidi is null || ((string?)bidi.Attribute(W+"val") ?? "1") is not ("1" or "true" or "on"))
            throw Fault("ترتیب راست‌به‌چپ جدول با نمونه تطابق ندارد.");
        if (table.Elements().Any(x => x.Name != W+"tblPr" && x.Name != W+"tblGrid" && x.Name != W+"tr"))
            throw Fault("جدول با الگوی سؤال تطابق ندارد.");
        var rows = table.Elements(W+"tr").ToArray();
        if (rows.Length is < 10 or > 26) throw Fault("تعداد ردیف‌ها نامعتبر است؛ احتمال اتصال دو جدول وجود دارد.");
        var r = rows.Select(x => x.Elements(W+"tc").ToArray()).ToArray();
        Expected(0,5); Expected(1,5); Expected(2,1,2,1,1); Expected(3,1,4);
        for (int i=4;i<r.Length-2;i++) Expected(i,1,1,3);
        Expected(r.Length-2,1,4); Expected(r.Length-1,1,4);
        if (!Norm(Text(r[0][0])).StartsWith("متن سناریو برای سوالات",StringComparison.Ordinal) ||
            !Norm(Text(r[2][2])).StartsWith("زمان سوال",StringComparison.Ordinal) ||
            Norm(Text(r[^2][0])) != "منبع:" || Norm(Text(r[^1][0])) != "توضیح:" || Text(r[2][0]).Length != 0)
            throw Fault("برچسب‌های ساختاری جدول با نمونه تطابق ندارند.");

        int number = Number(Text(r[3][0]));
        string stem = Text(r[3][1]), title = Text(r[2][1]);
        string scenario = Text(r[1][0]), seconds = Text(r[2][3]), source = Text(r[^2][1]), exp = Text(r[^1][1]);
        var options = new string?[r.Length-6]; int correct = 0;
        if (Norm(stem) == BlankStem) stem = "";
        if (Norm(title) == BlankTitle) title = "";
        for (int i=0;i<options.Length;i++)
        {
            var cells = r[i+4]; string flag = Text(cells[0]); var option = Text(cells[2]);
            if (Number(Text(cells[1])) != i+1) throw Fault("شمارهٔ گزینه‌ها باید یکتا و پشت سر هم باشد.");
            if (i < 4 && Norm(option) == BlankChoices[i]) option = "";
            if (flag.Length > 0)
            {
                if (flag != "*" || correct != 0) throw Fault("فقط یک ستاره در خانهٔ اختصاصی کلید مجاز است.");
                correct = i+1;
            }
            options[i] = Null(option);
        }
        if (stem.Length == 0 && title.Length == 0 && scenario.Length == 0 && seconds.Length == 0 && source.Length == 0 && exp.Length == 0 && correct == 0 && options.All(x => x is null))
            return (number,null);
        if (stem.Length == 0 || options.Count(x => x is not null) < 2 || correct == 0 || options[correct-1] is null)
            throw Fault("تنه، حداقل دو گزینهٔ پر و یک ستاره روی گزینهٔ غیرخالی لازم است.");
        if (scenario.Length > 0) throw Fault("ورود سناریوی مشترک در این مرحله فعال نیست؛ برای جلوگیری از گم‌شدن پیوند سؤال، این جدول ثبت نمی‌شود.");
        if (stem.Length > 12_000 || RichDocument.IsRich(stem) || title.Length > 500 || source.Length > 4000 || exp.Length > 12_000 || options.Any(x => x?.Length > 4000))
            throw Fault("اندازه یا نوع محتوای متنی سؤال خارج از محدوده است.");
        return (number,new ExamQuestionEdit { Stem = stem, Title = Null(title), Options = options, CorrectOption = correct,
            Seconds = seconds.Length == 0 ? null : Number(seconds), Source = Null(source), Explanation = Null(exp) });

        void Expected(int i, params int[] spans)
        {
            if (r[i].Length != spans.Length || rows[i].Elements().Any(x => x.Name != W+"trPr" && x.Name != W+"tblPrEx" && x.Name != W+"tc") ||
                rows[i].Element(W+"trPr")?.Elements().Any(x => x.Name == W+"gridBefore" || x.Name == W+"gridAfter") == true)
                throw Fault("خانه‌های جدول تغییر کرده‌اند.");
            for (int j=0;j<spans.Length;j++)
            {
                var pr = r[i][j].Element(W+"tcPr");
                if (pr?.Element(W+"hMerge") is not null || pr?.Element(W+"vMerge") is not null ||
                    Number((string?)pr?.Element(W+"gridSpan")?.Attribute(W+"val") ?? "1") != spans[j])
                    throw Fault("ادغام خانه‌ها با الگوی Word برابر نیست.");
            }
        }
    }
    private static string Raw(XElement e) => string.Concat(e.Descendants(W+"t").Select(x => x.Value));
    private static string Text(XElement cell)
    {
        if (cell.Elements().Any(x => x.Name != W+"tcPr" && x.Name != W+"p")) throw Fault("محتوا یا جدول تودرتو پشتیبانی نمی‌شود.");
        var paragraphs = new List<string>();
        foreach (var p in cell.Elements(W+"p"))
        {
            if (p.Elements().Any(x => x.Name != W+"pPr" && x.Name != W+"r" && x.Name != W+"proofErr"))
                throw Fault("عنصر غیرمتنی در سلول پشتیبانی نمی‌شود.");
            var run = p.Elements(W+"r").SelectMany(x => x.Elements()).ToArray();
            if (run.Any(x => !RunChildren.Contains(x.Name) || (x.Name == W+"br" && (string?)x.Attribute(W+"type") is not (null or "textWrapping"))))
                throw Fault("تصویر، فرمول یا عنصر پیچیده در این ورود متنی پشتیبانی نمی‌شود.");
            paragraphs.Add(string.Concat(run.Select(x => x.Name == W+"t" ? x.Value : x.Name == W+"tab" ? "\t" :
                x.Name == W+"br" || x.Name == W+"cr" ? "\n" : "")));
        }
        return string.Join("\n",paragraphs).Trim();
    }
    private static string? Null(string value) => value.Length == 0 ? null : value;
    private static string Norm(string value) => string.Join(' ',value.Replace('ي','ی').Replace('ك','ک').Replace('\u200c',' ')
        .Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries));
    private static int Number(string value)
    {
        var normalized = new string(value.Trim().Select(c => c is >= '۰' and <= '۹' ? (char)('0' + c-'۰') : c is >= '٠' and <= '٩' ? (char)('0' + c-'٠') : c).ToArray());
        if (normalized.Length > 9 || !int.TryParse(normalized,NumberStyles.None,CultureInfo.InvariantCulture,out int n) || n <= 0)
            throw Fault("شماره یا زمان باید عدد صحیح مثبت باشد.");
        return n;
    }
    private static FormatException Fault(string text) => new(text);
}
