using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using ReusableAccess.Contracts;
using System.Text.Json;
using System.Security.Cryptography;

namespace ReusableAccess.Infrastructure.Academics;

internal static class ExamDesignRules
{
    internal const int MaxItems = 200, MaxBank = 2000, MaxFile = 2_097_152;
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { MaxDepth = 24 };
    private static readonly Regex Space = new(@"\s+", RegexOptions.CultureInvariant);
    internal static string? Optional(string? s, int limit)
    {
        var v = LmsError.Text(s,limit,true);
        return v.Length == 0 ? null : v;
    }
    internal static string Plain(string s)
    {
        if (!RichDocument.IsRich(s)) return s;
        var xml = RichDocument.Read(s,8000,false,out _,out _);
        var pieces = xml.DescendantNodes().Select(n => n is System.Xml.Linq.XText t ? t.Value :
            n is System.Xml.Linq.XElement e && e.Name.LocalName is "p" or "br" or "li" or "td" or "th" ? "\n" : "");
        return string.Concat(pieces).Trim();
    }
    // Labels are matched on a conservative, locale-independent normalization. Do not strip minus signs/decimal points.
    internal static string Norm(string? value) => Space.Replace((value ?? "").Normalize(NormalizationForm.FormKC)
        .Replace('ي','ی').Replace('ى','ی').Replace('ك','ک').Replace('\u200c',' ')
        .Replace("\u200e","").Replace("\u200f","").Replace("\u0640","").Trim()," ").ToUpperInvariant();
    internal static ExamDesignQuestion ValidateQuestion(ExamDesignQuestion q, bool written = false)
    {
        q.Stem = RichBody.Text(q.Stem,8000);
        if (q.Stem.Length > 20000 || RichDocument.IsRich(q.Stem) && RichDocument.Read(q.Stem,8000,false,out _,out _)
            .Descendants().Any(n => n.Name.LocalName is "img" or "a")) throw LmsError.Invalid("در این نسخهٔ بانک، سؤال متنی و قالب‌بندی‌شده بدون لینک و تصویر پذیرفته می‌شود.");
        q.Title = Optional(q.Title,160);
        q.WordLabel = Optional(q.WordLabel,180);
        if (q.Points is decimal points && !ExamDesignCenterPaper.ValidPoints(points) || q.Bloom is { } bloom && !Enum.IsDefined(bloom))
            throw LmsError.Invalid("بارم سؤال یا سطح شناختی معتبر نیست.");
        if (q.Level is { } l && !Enum.IsDefined(l) || q.Seconds is < 1 or > 14400 || q.OriginalNumber is < 1 ||
            q.Weight is <=0 or >100 || q.Penalty is <0 or >100 || q.Penalty > (q.Weight ?? 1))
            throw LmsError.Invalid("زمان، دشواری یا وزن/نمرهٔ منفی معتبر نیست.");
        if (written)
        {
            if (q.Options is not {Length:0} || q.Key.HasValue || q.BankId.HasValue || q.Ai)
                throw LmsError.Invalid("سؤال تشریحی نباید گزینه، کلید یا پیوند به بانک تستی داشته باشد.");
        }
        else
        {
            if (q.Options is not { Length: >=4 and <=12 } || q.Key is not int key || key < 1 || key > q.Options.Length)
                throw LmsError.Invalid("تعداد گزینه یا کلید معتبر نیست.");
            q.Options = q.Options.Select(x => Optional(x,1700)).ToArray();
            var options = q.Options.OfType<string>().Select(Norm).ToArray();
            if (options.Length < 2 || options.Distinct().Count() != options.Length || q.Options[key-1] is null ||
                q.Options.Skip(4).Any(x => x is null)) throw LmsError.Invalid("حداقل دو گزینهٔ متفاوت و یک کلید روی گزینهٔ غیرخالی لازم است.");
        }
        q.Topic = Optional(q.Topic,100); q.ScenarioTitle = Optional(q.ScenarioTitle,180); q.Scenario = Optional(q.Scenario,8000);
        if ((q.ScenarioTitle is null) != (q.Scenario is null)) throw LmsError.Invalid("عنوان و متن سناریو باید با هم تعیین شوند یا هر دو خالی بمانند.");
        if (q.ScenarioTitle is null) q.KeepScenarioTogether = false;
        q.Source = Optional(q.Source,1200); q.Rationale = Optional(q.Rationale,4000); q.TeacherEvidence=Optional(q.TeacherEvidence,360);
        if (q.Ai && !q.AiReviewed) throw LmsError.Invalid("سؤال هوش مصنوعی باید ابتدا توسط استاد بررسی و تأیید شود.");
        q.AiReviewed = q.Ai && q.AiReviewed;
        return q;
    }
    internal static void Validate(ExamDesignForm f)
    {
        if (f.Id == Guid.Empty || !Enum.IsDefined(f.Mode) || !Enum.IsDefined(f.Timing) || f.Items is not { Length: >0 and <=MaxItems })
            throw LmsError.Invalid("طرح باید دست‌کم یک سؤال و حداکثر ۲۰۰ سؤال معتبر داشته باشد.");
        if (f.Mode != ExamDesignMode.Bank) f.Title = LmsError.Text(f.Title,180);
        f.Description = Optional(f.Description,2000);
        f.ArchiveNote = Optional(f.ArchiveNote,300);
        if (f.TargetPoints is decimal target && !ExamDesignCenterPaper.ValidPoints(target))
            throw LmsError.Invalid("بارم هدف آزمون معتبر نیست.");
        if (f.Minutes is <1 or >240 || f.DefaultQuestionSeconds is <1 or >14400 || f.ScoreScale is <=0 or >1000) throw LmsError.Invalid("مدت یا مقیاس آزمون نامعتبر است.");
        if (f.StartsUtc is { } s) f.StartsUtc = LmsError.Instant(s);
        if (f.EndsUtc is { } e) f.EndsUtc = LmsError.Instant(e);
        if (f.LastStartUtc is { } a) f.LastStartUtc = LmsError.Instant(a);
        var seen = new HashSet<Guid>();
        var scenario = new Dictionary<string,(string Text,bool Locked)>(StringComparer.Ordinal);
        foreach (var q in f.Items)
        {
            if (q is null || q.Id == Guid.Empty || !seen.Add(q.Id)) throw LmsError.Invalid("شناسهٔ سؤال خالی یا تکراری است.");
            if (f.Mode == ExamDesignMode.Electronic && q.Options is { Length: > 6 })
                throw LmsError.Invalid("سؤال آزمون آنلاین حداکثر ۶ گزینه دارد.");
            ValidateQuestion(q, f.Mode == ExamDesignMode.Written);
            if (q.ScenarioTitle is { } title)
            {
                var k = Norm(title); var v = (Norm(q.Scenario),q.KeepScenarioTogether);
                if (scenario.TryGetValue(k,out var existing) && v != existing)
                    throw LmsError.Invalid("متن یا وضعیت یکپارچگیِ دو سؤال با عنوان سناریوی یکسان متفاوت است؛ قبل از ثبت اصلاح کنید.");
                scenario[k] = v;
            }
        }
    }
    internal static void ReadyCenterPaper(ExamDesignForm f)
    {
        if (f.CenterPaperVersion==0)return; // Existing submissions and drafts retain their old format.
        if(f.CenterPaperVersion!=ExamDesignCenterPaper.FourChoice || f.Items.Length==0)
            throw LmsError.Invalid("نسخهٔ قالب مرکز معتبر نیست یا آزمون سؤال ندارد.");
        for(int i=0;i<f.Items.Length;i++)
            if(ExamDesignCenterPaper.QuestionIssue(f.Items[i]) is { } issue)
                throw LmsError.Invalid($"سؤال {i+1}: {issue}");
        if(ExamDesignCenterPaper.TotalIssue(f.TargetPoints,f.Items) is { } total)throw LmsError.Invalid(total);
        // The official cell serves as both title and scenario reference; do not attach an independent item by accident.
        var scenarioLabels=f.Items.Where(q=>q.ScenarioTitle is not null).Select(q=>Norm(q.ScenarioTitle)).ToHashSet(StringComparer.Ordinal);
        if(f.Items.Any(q=>q.ScenarioTitle is null && q.WordLabel is not null && scenarioLabels.Contains(Norm(q.WordLabel))))
            throw LmsError.Invalid("عنوان Word یک سؤال مستقل با عنوان سناریو یکسان است؛ عنوان آن را اصلاح کنید.");
    }
    internal static void Ready(ExamDesignForm f)
    {
        if (f.StartsUtc is not { } start || f.Minutes is not >0) throw LmsError.Invalid("تاریخ، ساعت و مدت پیش از ارسال یا انتشار الزامی‌اند.");
        if (f.Mode != ExamDesignMode.Electronic) return;
        if (f.LastStartUtc is not { } last || last < start || f.Timing == ExamDesignTiming.CommonEnd &&
            (f.EndsUtc is not { } end || end <= start || last > end)) throw LmsError.Invalid("مهلت شروع و پایان مشترک با ساعت آغاز سازگار نیستند.");
    }
    internal static void ReadyOnlinePublication(ExamDesignForm f)
    {
        Ready(f);
        if (f.LastStartUtc <= f.StartsUtc)
            throw LmsError.Invalid("آخرین زمان مجاز شروع باید پس از آغاز باشد.");
        if (f.ScoreScale is decimal scale && (scale <= 0 || scale > 1000 || decimal.Round(scale,2) != scale))
            throw LmsError.Invalid("مقیاس نمره باید مثبت و حداکثر با دو رقم اعشار باشد.");
        if (f.Items.Any(q => q.Options is not { Length: >= 4 and <= 6 } || q.Key is not int key ||
            key < 1 || key > q.Options.Length || q.Options.Any(string.IsNullOrWhiteSpace) ||
            q.Options.Select(Norm).Distinct().Count() != q.Options.Length))
            throw LmsError.Invalid("برای انتشار آنلاین، هر سؤال باید ۴ تا ۶ گزینهٔ پُر و متفاوت و یک پاسخ درست داشته باشد.");
    }
    internal static DateTimeOffset ResultsClose(ExamDesignForm f) => Deadline(f, f.LastStartUtc!.Value);
    internal static bool AppealOpen(DateTimeOffset published, DateTimeOffset now) => now >= published && now < published.AddHours(72);
    internal static decimal ResultScore(ExamDesignForm form, int[] keys, int?[] choices)
    {
        if (choices.Length != form.Items.Length || keys.Length != choices.Length)
            throw LmsError.Conflict("تعداد سؤال‌ها، پاسخ‌ها و کلید برابر نیست.");
        decimal earned = 0, possible = 0;
        for (var i = 0; i < choices.Length; i++)
        {
            var q = form.Items[i];
            var weight = q.Weight ?? 1m;
            possible += weight;
            if (choices[i] is int picked) earned += picked == keys[i] ? weight : -(q.Penalty ?? 0m);
        }
        var scale = form.ScoreScale ?? 20m;
        return Math.Round(Math.Clamp(earned / possible * scale, 0m, scale), 2, MidpointRounding.AwayFromZero);
    }
    internal static DateTimeOffset Deadline(ExamDesignForm f, DateTimeOffset actual)
    {
        var personal = actual.AddMinutes(f.Minutes!.Value);
        return f.Timing == ExamDesignTiming.CommonEnd && f.EndsUtc < personal ? f.EndsUtc.Value : personal;
    }
    internal static int[] Quotas(ExamDesignQuotas q, int total)
    {
        if (q is null) throw LmsError.Invalid("سهمیه‌های دشواری را وارد کنید.");
        int[] v = [q.Easy,q.Medium,q.Hard,q.VeryHard];
        if (total is < 1 or > MaxItems || v.Any(x => x is < 0 or > MaxItems) || v.Sum() != total)
            throw LmsError.Invalid("جمع سهمیه‌های چهار سطح باید با تعداد درخواستی برابر باشد.");
        return v;
    }
    internal static ExamDesignVisibleQuestion Visible(ExamDesignQuestion q,int number) => new(number,q.Stem,q.Options,q.ScenarioTitle,q.Scenario,q.Source);
    internal static HashSet<string> Grams(string v)
    {
        if (v.Length < 3) return [v];
        var s = new HashSet<string>(StringComparer.Ordinal);
        for (var i=0;i+2<v.Length;i++) s.Add(v.Substring(i,3));
        return s;
    }
    internal sealed class Similar(ExamDesignQuestion q)
    {
        internal ExamDesignQuestion Item { get; } = q;
        internal string Stem { get; } = Norm(Plain(q.Stem));
        internal HashSet<string> Stamp { get; } = Grams(Norm(Plain(q.Stem)));
        internal HashSet<string> Options { get; } = q.Options.OfType<string>().Select(Norm).ToHashSet(StringComparer.Ordinal);
        internal string[] Ordered { get; } = q.Options.OfType<string>().Select(Norm).ToArray();
        internal string Key { get; } = q.Key is int k && k>0 && k<=q.Options.Length ? Norm(q.Options[k-1]) : "";
        internal string Scenario { get; } = Norm(q.Scenario);
    }
    internal static double Similarity(Similar a, Similar b)
    {
        static double Dice(HashSet<string> x,HashSet<string> y) => 2d * x.Count(y.Contains) / Math.Max(1,x.Count+y.Count);
        // Require related stems, not only identical distractors; a same stem with revised options reaches review.
        var stem = Dice(a.Stamp,b.Stamp);
        return a.Stem==b.Stem ? Math.Max(.90, .72+ .28*Dice(a.Options,b.Options)) : stem * (.72 + .28*Dice(a.Options,b.Options));
    }
    internal static bool Conflict(Similar a,Similar b) => a.Key!=b.Key || a.Scenario!=b.Scenario || a.Options.SetEquals(b.Options) &&
        !a.Ordered.SequenceEqual(b.Ordered) && a.Ordered.Any(x=> x.Contains("همه",StringComparison.Ordinal) || x.Contains("مورد",StringComparison.Ordinal) || x.Contains("ABOVE",StringComparison.Ordinal) || x.Contains("BELOW",StringComparison.Ordinal));
}

internal sealed class ExamDesignProtection(IDataProtectionProvider pp)
{
    private readonly IDataProtector _root = pp.CreateProtector("LMS.ExamDesigner.v1");
    private IDataProtector For(string type, Guid id, Guid scope, Guid owner) => _root.CreateProtector(type)
        .CreateProtector(id.ToString("N")).CreateProtector(scope.ToString("N")).CreateProtector(owner.ToString("N"));
    internal byte[] Pack<T>(string type, Guid id, Guid scope, Guid owner, T payload) =>
        For(type,id,scope,owner).Protect(JsonSerializer.SerializeToUtf8Bytes(payload,ExamDesignRules.Json));
    internal T Open<T>(string type,Guid id,Guid scope, Guid owner,byte[] payload) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(For(type,id,scope,owner).Unprotect(payload),ExamDesignRules.Json) ??
                throw new JsonException("Missing protected content");
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException)
        { throw new ReusableAccess.Application.Errors.UseCaseException(503,"بازیابی محتوای محافظت‌شده ممکن نشد؛ مدیر سامانه حلقهٔ کلید API را بررسی کند."); }
    }
}
