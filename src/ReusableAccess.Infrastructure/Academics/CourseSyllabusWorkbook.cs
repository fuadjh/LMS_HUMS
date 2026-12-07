using System.Globalization;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Identity;

namespace ReusableAccess.Infrastructure.Academics;

internal static class CourseSyllabusWorkbook
{
    internal const int Schema = 1;
    private const string Meta = "مشخصات", Topics = "سرفصل‌ها", Methods = "روش تدریس", Assess = "ارزشیابی", References = "منابع";
    private static readonly RosterWorkbook.Sheet[] Sheets =
    [
        new(Meta, ["field", "value"], [0]),
        new(Topics, ["id", "parent_id", "order", "kind", "title", "description", "hours"], [0, 1]),
        new(Methods, ["kind", "text"], [0, 1]), new(Assess, ["kind", "text"], [0, 1]), new(References, ["kind", "text"], [0, 1])
    ];
    private static readonly string[] Keys = ["course_code", "course_title", "unit_type", "prerequisites", "concurrent", "theory_credits", "practice_credits", "theory_hours", "practice_hours", "goal", "description"];
    private static string Digits(string value) => IdentityRules.NormalizeDigits(value.Trim()).Replace('٫', '.').Replace('/', '.');
    private static bool Decimal(string value, decimal max, out decimal n) => decimal.TryParse(Digits(value), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out n) && n >= 0 && n <= max && decimal.Round(n, 2) == n;
    private static bool Integer(string value, int max, out int n) => int.TryParse(Digits(value), NumberStyles.None, CultureInfo.InvariantCulture, out n) && n >= 0 && n <= max;
    private static bool Identifier(string value) => value.Length is >= 1 and <= 48 && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
    private static string Kind(string value) => value.ToLowerInvariant() switch
    { "theory" or "نظری" => "theory", "practice" or "عملی" => "practice", _ => "" };
    internal static SyllabusPreview Read(Stream stream, string courseCode, CancellationToken ct)
    {
        var source = RosterWorkbook.ReadSyllabus(stream, Sheets);
        var issues = new List<SyllabusIssue>();
        void Error(string sheet, int line, string msg) { if (issues.Count < 200) issues.Add(new(sheet, line, msg)); }
        foreach (var (sheet, rows) in source)
            foreach (var r in rows) { ct.ThrowIfCancellationRequested(); if (r.Error is not null) Error(sheet, r.Line, r.Error); }
        var values = new Dictionary<string, RosterWorkbook.RawRow>(StringComparer.Ordinal);
        foreach (var row in source[Meta].Where(r => r.Error is null))
        {
            var key = row.Values[0];
            if (!Keys.Contains(key)) Error(Meta, row.Line, "کلید مشخصات در قالب تعریف نشده است.");
            else if (!values.TryAdd(key, row)) Error(Meta, row.Line, "این مشخصه تکراری است.");
        }
        string Value(string key) => values.TryGetValue(key, out var r) ? r.Values[1] : "";
        int Line(string key) => values.TryGetValue(key, out var r) ? r.Line : 1;
        foreach (var key in Keys)
            if (Value(key).Length == 0) Error(Meta, Line(key), $"مقدار {key} الزامی است؛ برای نبود پیش‌نیاز یا هم‌زمان «ندارد» بنویسید.");
        // Course IDs come from the selected catalog row, never from the workbook. Leading zeros are significant.
        if (!IdentityRules.NormalizeDigits(Value("course_code")).Equals(IdentityRules.NormalizeDigits(courseCode), StringComparison.OrdinalIgnoreCase))
            Error(Meta, Line("course_code"), "کد درس فایل با کد درس انتخاب‌شده یکسان نیست.");
        if (Value("course_title").Length > 180 || Value("unit_type").Length > 80 || Value("prerequisites").Length > 500 || Value("concurrent").Length > 500)
            Error(Meta, 1, "عنوان، نوع واحد یا شرح پیش‌نیاز/هم‌زمان بیش از حد طولانی است.");
        if (!Decimal(Value("theory_credits"), 60, out var tc)) Error(Meta, Line("theory_credits"), "واحد نظری عدد معتبر نیست.");
        if (!Decimal(Value("practice_credits"), 60, out var pc)) Error(Meta, Line("practice_credits"), "واحد عملی عدد معتبر نیست.");
        if (!Integer(Value("theory_hours"), 3000, out var th)) Error(Meta, Line("theory_hours"), "ساعت نظری باید عدد صحیح باشد.");
        if (!Integer(Value("practice_hours"), 3000, out var ph)) Error(Meta, Line("practice_hours"), "ساعت عملی باید عدد صحیح باشد.");
        if (tc + pc <= 0) Error(Meta, 1, "مجموع واحدها باید مثبت باشد.");
        var rowsById = new Dictionary<string, (SyllabusTopic Topic, int Line)>(StringComparer.OrdinalIgnoreCase);
        var orderKeys = new HashSet<(string Kind, string Parent, int Order)>();
        foreach (var row in source[Topics].Where(r => r.Error is null))
        {
            ct.ThrowIfCancellationRequested();
            var v = row.Values;
            var id = v[0].ToLowerInvariant(); var parent = v[1].Length == 0 ? null : v[1].ToLowerInvariant(); var kind = Kind(v[3]);
            if (!Identifier(id) || parent is not null && !Identifier(parent)) { Error(Topics, row.Line, "شناسه‌ها باید از حروف انگلیسی، رقم، خط تیره یا زیرخط تشکیل شوند."); continue; }
            if (!Integer(v[2], 10000, out var order) || order == 0 || kind.Length == 0 || v[4].Length is 0 or > 250)
            { Error(Topics, row.Line, "ترتیب مثبت، نوع نظری/عملی و عنوان معتبر الزامی‌اند."); continue; }
            decimal? hours = null;
            if (v[6].Length != 0)
            {
                if (!Decimal(v[6], kind == "theory" ? th : ph, out var h)) Error(Topics, row.Line, "ساعت ردیف نامعتبر یا بیشتر از کل ساعت همان بخش است.");
                else hours = h;
            }
            if (!rowsById.TryAdd(id, (new(id, parent, order, kind, v[4], v[5], hours), row.Line))) Error(Topics, row.Line, "شناسهٔ سرفصل تکراری است.");
            if (!orderKeys.Add((kind, parent ?? "", order))) Error(Topics, row.Line, "ترتیب در میان سرفصل‌های هم‌سطح تکراری است.");
        }
        if (rowsById.Count == 0) Error(Topics, 1, "حداقل یک سرفصل لازم است.");
        if (th > 0 && !rowsById.Values.Any(x => x.Topic.Kind == "theory")) Error(Topics, 1, "برای ساعات نظری، سرفصل نظری لازم است.");
        if (ph > 0 && !rowsById.Values.Any(x => x.Topic.Kind == "practice")) Error(Topics, 1, "برای ساعات عملی، سرفصل عملی لازم است.");
        foreach (var (topic, line) in rowsById.Values)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { topic.Id };
            var parent = topic.ParentId;
            while (parent is not null)
            {
                if (!seen.Add(parent) || seen.Count > 8) { Error(Topics, line, "ساختار سرفصل حلقه دارد یا بیش از ۸ سطح است."); break; }
                if (!rowsById.TryGetValue(parent, out var ancestor) || ancestor.Topic.Kind != topic.Kind)
                { Error(Topics, line, "سرفصل مادر باید موجود و از همان نوع نظری/عملی باشد."); break; }
                parent = ancestor.Topic.ParentId;
            }
        }
        SyllabusListItem[] List(string sheet)
        {
            var list = new List<SyllabusListItem>();
            foreach (var r in source[sheet].Where(r => r.Error is null))
            {
                if (r.Values[0].Length is 0 or > 100 || r.Values[1].Length == 0) Error(sheet, r.Line, "نوع و متن الزامی‌اند.");
                else list.Add(new(r.Values[0], r.Values[1]));
            }
            return list.ToArray();
        }
        var methods = List(Methods); var assessments = List(Assess); var references = List(References);
        if (issues.Count != 0) return new(null, issues.ToArray());
        var topics = rowsById.Values.Select(x => x.Topic).OrderBy(x => x.Kind == "theory" ? 0 : 1)
            .ThenBy(x => x.ParentId, StringComparer.Ordinal).ThenBy(x => x.Order).ThenBy(x => x.Id, StringComparer.Ordinal).ToArray();
        return new(new(Schema, new(courseCode, Value("course_title"), Value("unit_type"), Value("prerequisites"), Value("concurrent"),
            tc, pc, th, ph, Value("goal"), Value("description")), topics, methods, assessments, references), []);
    }
}
