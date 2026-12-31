using Microsoft.EntityFrameworkCore;
using ReusableAccess.Application.Academics;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class LmsExamDesign : IExamBankManagement
{
    private IQueryable<ExamDesignBankItem> ManagedBank => data.Read<ExamDesignBankItem>().Where(q => q.OwnerId == access.ActorId);
    private IQueryable<CatalogCourse> BankScope()
    {
        var actor = access.ActorId;
        var owned = ManagedBank;
        return data.Read<CatalogCourse>().Where(c => owned.Any(q => q.CourseId == c.Id) ||
            c.Active && data.Read<Offering>().Any(o => o.CourseId == c.Id && o.LeadId == actor && o.Active));
    }
    private async Task DemandBank(Guid course, bool write, CancellationToken ct)
    {
        DemandEnabled();
        await access.AsTeacher(LmsPermissions.Teach, ct);
        if (write) await access.AsTeacher(LmsPermissions.Content, ct);
        if (!await BankScope().AnyAsync(c => c.Id == course, ct)) throw LmsError.Missing();
    }
    private IQueryable<ExamDesignBankItem> BankRows(Guid course, bool tracking = false) =>
        (tracking ? data.Db.Set<ExamDesignBankItem>().AsQueryable() : data.Read<ExamDesignBankItem>())
            .Where(x => x.CourseId == course && x.OwnerId == access.ActorId);
    private static Guid BankRevision(ExamDesignBankItem row) => row.ManagementRevision ?? row.Id;

    public async Task<ExamBankManagedCourse[]> BankCourses(CancellationToken ct)
    {
        DemandEnabled();
        await access.AsTeacher(LmsPermissions.Teach, ct);
        var canManage = access.HasTeacher(LmsPermissions.Content);
        var aiAvailable = canManage && await ai.BankEnabled(ct);
        return await BankScope().OrderBy(c => c.Title).ThenBy(c => c.Id)
            .Select(c => new ExamBankManagedCourse(Id: c.Id, Code: c.Code, Title: c.Title, CanManage: canManage) { AiAvailable = aiAvailable }).ToArrayAsync(ct);
    }
    public async Task<ExamBankEntries> BankEntries(Guid course, int page, bool retired, CancellationToken ct)
    {
        await DemandBank(course, false, ct);
        page = Math.Clamp(page, 1, int.MaxValue / PageSize);
        var bank = BankRows(course);
        var parts = await ExcelParts(course, ct);
        var rows = await bank.Where(q => (q.RetiredUtc != null) == retired).OrderByDescending(q => q.CreatedUtc).ThenBy(q => q.Id)
            .Skip((page - 1) * PageSize).Take(PageSize + 1).ToArrayAsync(ct);
        return new(rows.Take(PageSize).Select(row =>
        {
            ct.ThrowIfCancellationRequested();
            var q = BankBody(row);
            return new ExamBankEntry(row.Id, BankRevision(row), q.Title, ExamDesignRules.Plain(q.Stem), q.Topic, q.Level, row.RetiredUtc)
                { Origin = q.BankOrigin, ScenarioTitle = q.ScenarioTitle };
        }).ToArray(), page, rows.Length > PageSize, parts.Count);
    }
    public async Task<ExamBankBrowse> BrowseBank(Guid course, int page, bool retired, string? term, int? difficulty,
        bool? scenario, string? topic, bool includeTopics, CancellationToken ct)
    {
        await DemandBank(course, false, ct);
        page = Math.Clamp(page, 1, int.MaxValue / PageSize);
        var skip = (page - 1) * PageSize;
        var search = ExamDesignRules.Norm(ExamDesignRules.Optional(term,140));
        var tab = ExamDesignRules.Optional(topic,600);
        if (tab is not null && tab != "none" && (!tab.StartsWith("topic:", StringComparison.Ordinal) || tab.Length == 6))
            throw LmsError.Invalid("تب مبحث معتبر نیست.");
        if (difficulty is < 0 or > 4) throw LmsError.Invalid("دشواری معتبر نیست.");
        var query = BankRows(course).Where(r => (r.RetiredUtc != null) == retired);
        if (difficulty is int level) query = level == 0 ? query.Where(r => r.Level == null) : query.Where(r => r.Level == level);
        var projected = query.OrderByDescending(r => r.CreatedUtc).ThenBy(r => r.Id)
            .Select(r => new { r.Id, r.ManagementRevision, r.RetiredUtc, r.Level, r.Body });
        // Only unfiltered pages can seek by offset before reading protected content.
        var sqlPage = !includeTopics && search.Length == 0 && tab is null && !scenario.HasValue;
        if (sqlPage) { projected = projected.Skip(skip).Take(PageSize + 1); skip = 0; }
        var topics = new Dictionary<string, (string Label, int Count)>(StringComparer.Ordinal);
        var rows = new List<ExamBankEntry>(PageSize + 1);
        await foreach (var row in projected.AsAsyncEnumerable().WithCancellation(ct))
        {
            ct.ThrowIfCancellationRequested();
            var q = crypto.Open<ExamDesignQuestion>("bank", row.Id, course, access.ActorId, row.Body);
            if (scenario is bool hasScenario && hasScenario != (q.ScenarioTitle is not null)) continue;
            var stem = ExamDesignRules.Plain(q.Stem);
            if (search.Length > 0 && !ExamDesignRules.Norm($"{q.Title} {q.Topic} {stem} {string.Join(" ", q.Options)}")
                .Contains(search, StringComparison.Ordinal)) continue;
            var label = ExamDesignRules.Norm(q.Topic);
            var key = label.Length == 0 ? "none" : "topic:" + label;
            if (includeTopics)
                topics[key] = topics.TryGetValue(key, out var t) ? (t.Label, t.Count + 1) : (label.Length == 0 ? "بدون مبحث" : q.Topic!, 1);
            if (tab is not null && tab != key) continue;
            if (skip > 0) { skip--; continue; }
            if (rows.Count < PageSize + 1)
                rows.Add(new(row.Id, row.ManagementRevision ?? row.Id, q.Title, stem, q.Topic, (ExamDesignLevel?)row.Level, row.RetiredUtc)
                    { Origin = q.BankOrigin, ScenarioTitle = q.ScenarioTitle });
            if (!includeTopics && rows.Count > PageSize) break;
        }
        var groups = includeTopics ? topics.OrderBy(x=>x.Key=="none").ThenBy(x=>x.Value.Label,StringComparer.Ordinal)
            .Select(x=>new ExamDesignBankTopic(x.Key,x.Value.Label,x.Value.Count)).ToArray() : null;
        return new(rows.Take(PageSize).ToArray(), page, rows.Count > PageSize, groups);
    }

    public async Task<int> BankExportParts(Guid course, CancellationToken ct)
    {
        await DemandBank(course, false, ct);
        return (await ExcelParts(course, ct)).Count;
    }

    private static void ApplyBankDetails(ExamDesignQuestion q, ExamBankQuestionDetails? details)
    {
        if (details is null) return;
        q.Bloom = details.Bloom; q.Seconds = details.Seconds; q.Weight = details.Weight;
        q.Penalty = details.Penalty; q.Source = details.Source; q.Rationale = details.Rationale;
    }

    public Task<Guid> CreateBankEntry(Guid course, ExamBankCreate input, CancellationToken ct) => Write(async () =>
    {
        await using var tx = await data.Transaction(ct);
        await DemandBank(course, true, ct);
        var q = new ExamDesignQuestion
        {
            Id = Guid.NewGuid(), Title = input.Title, Stem = input.Stem, Topic = input.Topic, Level = input.Level,
            Options = input.Options, Key = input.Key, BankOrigin = ExamBankOrigin.Human
        };
        ApplyBankDetails(q, input.Details);
        ExamDesignRules.ValidateQuestion(q);
        if (q.Options is not { Length: >= 4 and <= 6 } || q.Options.Any(string.IsNullOrWhiteSpace))
            throw LmsError.Invalid("برای سؤال تازهٔ بانک، ۴ تا ۶ گزینهٔ پُر و متفاوت وارد کنید.");
        await EnsureBankEntrySpace(course, q, ct);
        var entry = NewBankItem(q, course, null);
        data.Db.Add(entry);
        return await data.Finish(tx, entry.Id, entry.Id, ct);
    });

    private async Task EnsureBankEntrySpace(Guid course, ExamDesignQuestion q, CancellationToken ct)
    {
        if (await OwnBank(course).CountAsync(ct) >= ExamDesignRules.MaxBank)
            throw LmsError.Conflict("ظرفیت سؤال‌های فعال بانک تکمیل است.");
        var fingerprint = ExamDesignRules.Norm(ExamDesignRules.Plain(q.Stem));
        await foreach (var row in BankRows(course).Select(r => new { r.Id,r.Body }).AsAsyncEnumerable().WithCancellation(ct))
        {
            var existing = crypto.Open<ExamDesignQuestion>("bank",row.Id,course,access.ActorId,row.Body);
            if (ExamDesignRules.Norm(ExamDesignRules.Plain(existing.Stem)) == fingerprint)
                throw LmsError.Conflict("متن سؤال در بانک این درس (فعال یا ازرده‌خارج‌شده) تکراری است.");
        }
    }

    public async Task<ExamBankEditData> BankEdit(Guid course, Guid id, CancellationToken ct)
    {
        await DemandBank(course, true, ct);
        var row = await BankRows(course).SingleOrDefaultAsync(r => r.Id == id && r.RetiredUtc == null, ct) ?? throw LmsError.Missing();
        var q = BankBody(row, true);
        return new(BankRevision(row), q, q.KeepScenarioTogether);
    }
    public Task<bool> UpdateBankEntry(Guid course, Guid id, ExamBankUpdate input, CancellationToken ct) => Write(async () =>
    {
        await using var tx = await data.Transaction(ct);
        await DemandBank(course, true, ct);
        var row = await BankRows(course, true).SingleOrDefaultAsync(r => r.Id == id && r.RetiredUtc == null, ct) ?? throw LmsError.Missing();
        Rev(BankRevision(row), input.Revision);
        var q = BankBody(row, true);
        var before = QuestionContent(q);
        if (input.Options is { } options && options.Length > Math.Max(6, q.Options.Length))
            throw LmsError.Invalid("تعداد گزینه‌ها از سقف این سؤال بیشتر است.");
        q.Title = input.Title; q.Stem = input.Stem; q.Topic = input.Topic; q.Level = input.Level;
        q.Options = input.Options; q.Key = input.Key;
        ApplyBankDetails(q, input.Details);
        ExamDesignRules.ValidateQuestion(q);
        q.BankOrigin = AfterContentEdit(q.BankOrigin,before,q);
        row.Level = (int?)q.Level;
        row.Body = crypto.Pack("bank", row.Id, course, row.OwnerId, Clone(q, false));
        row.Answer = crypto.Pack("bank-key", row.Id, course, row.OwnerId, new[] { input.Key });
        row.ManagementRevision = Guid.NewGuid();
        return await data.Finish(tx, true, id, ct);
    });
    public Task<int> RetireBankEntry(Guid course, Guid id, ExamBankRetire input, CancellationToken ct) => Write(async () =>
    {
        await using var tx = await data.Transaction(ct);
        await DemandBank(course, true, ct);
        var active = BankRows(course, true).Where(r => r.RetiredUtc == null);
        var row = await active.SingleOrDefaultAsync(r => r.Id == id, ct) ?? throw LmsError.Missing();
        Rev(BankRevision(row), input.Revision);
        var q = BankBody(row);
        ExamDesignBankItem[] group = [row];
        if (q.KeepScenarioTogether && q.BankCluster is Guid cluster)
        {
            var peers = await active.Where(r => r.OriginExamId == row.OriginExamId).ToArrayAsync(ct);
            group = peers.Where(r => r.Id == row.Id || BankBody(r).BankCluster == cluster).ToArray();
        }
        foreach (var member in group)
        {
            ct.ThrowIfCancellationRequested();
            member.RetiredUtc = data.Now;
            member.ManagementRevision = Guid.NewGuid();
        }
        return await data.Finish(tx, group.Length, id, ct);
    });

    public async Task<byte[]> ExportBank(Guid course, int part, CancellationToken ct)
    {
        await DemandBank(course, false, ct);
        var groups = await ExcelParts(course, ct);
        if (part < 1 || part > groups.Count) throw LmsError.Missing();
        var questions = groups[part - 1].Select(r => { ct.ThrowIfCancellationRequested(); return BankBody(r, true); }).ToArray();
        return ExamBankWorkbook.Export(questions, ct);
    }
    private async Task<List<List<ExamDesignBankItem>>> ExcelParts(Guid course, CancellationToken ct)
    {
        var rows = await OwnBank(course).OrderBy(r => r.CreatedUtc).ThenBy(r => r.Id).Take(ExamDesignRules.MaxBank + 1).ToArrayAsync(ct);
        if (rows.Length > ExamDesignRules.MaxBank) throw LmsError.Conflict("سقف بازیابی بانک تجاوز کرده است.");
        var items = rows.Select(row => { ct.ThrowIfCancellationRequested(); return (Row: row, Question: BankBody(row)); }).ToArray();
        var parts = new List<List<ExamDesignBankItem>> { new() };
        foreach (var bundle in items.GroupBy(x => x.Question.KeepScenarioTogether ? x.Question.BankCluster ?? x.Row.Id : x.Row.Id))
        {
            var sorted = bundle.OrderBy(x => x.Question.OriginalNumber).ThenBy(x => x.Row.Id).Select(x => x.Row).ToArray();
            var current = parts[^1];
            if (current.Count != 0 && current.Count + sorted.Length > ExamBankWorkbook.PartSize)
            { current = new(); parts.Add(current); }
            current.AddRange(sorted);
        }
        return parts;
    }

    public Task<ExamBankImportReport> ImportBank(Guid course, ExamBankWorkbookInput input, bool apply, CancellationToken ct) => Write(async () =>
    {
        await DemandBank(course, true, ct);
        var source = ExamBankWorkbook.Import(input.Bytes);
        await using var tx = apply ? await data.Transaction(ct) : null;
        if (apply) await DemandBank(course, true, ct);
        var bank = BankRows(course);
        var active = await bank.CountAsync(r => r.RetiredUtc == null, ct);
        var stems = new HashSet<string>(StringComparer.Ordinal);
        await foreach (var row in bank.AsAsyncEnumerable().WithCancellation(ct))
            stems.Add(ExamDesignRules.Norm(ExamDesignRules.Plain(BankBody(row).Stem)));
        var result = new List<ExamBankWorkbookRow>();
        var batch = new List<ExamDesignQuestion>();
        foreach (var row in source)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var q = ExamBankWorkbook.Question(row);
                ExamDesignRules.ValidateQuestion(q);
                var fingerprint = ExamDesignRules.Norm(ExamDesignRules.Plain(q.Stem));
                if (fingerprint.Length == 0) throw LmsError.Invalid("متن سؤال خالی است.");
                if (!stems.Add(fingerprint)) { result.Add(new(row.Line, "duplicate", "متن سؤال در همین فایل یا بانک مقصد، از جمله بایگانی، تکرار شده است.")); continue; }
                batch.Add(q);
                result.Add(new(row.Line, "ready"));
            }
            catch (UseCaseException ex) { result.Add(new(row.Line, "invalid", ex.Message)); }
            catch (Exception ex) when (ex is FormatException or OverflowException) { result.Add(new(row.Line, "invalid", "ستون عددی یا شناسهٔ سناریو معتبر نیست.")); }
        }
        var ready = result.Count > 0 && result.All(x => x.Status == "ready");
        if (ready && active + batch.Count > ExamDesignRules.MaxBank) { result.Add(new(0, "invalid", "سقف سؤال فعال بانک ۲۰۰۰ است.")); ready = false; }
        if (ready)
        {
            foreach (var group in batch.Where(q => q.KeepScenarioTogether).GroupBy(q => q.BankCluster))
            {
                var first = group.First();
                if (group.Key is null || group.Any(q => q.ClusterSize != group.Count() || q.Scenario != first.Scenario ||
                    ExamDesignRules.Norm(q.ScenarioTitle) != ExamDesignRules.Norm(first.ScenarioTitle)))
                { result.Add(new(0, "invalid", "تمام اعضای سناریوی یکپارچه باید در یک فایل ورود باشند.")); ready = false; break; }
                var newCluster = Guid.NewGuid();
                foreach (var member in group) member.BankCluster = newCluster;
            }
        }
        if (!apply || !ready) return new(result.ToArray(), ready, 0);
        foreach (var q in batch) data.Db.Add(NewBankItem(q, course, null));
        return await data.Finish(tx!, new ExamBankImportReport(result.ToArray(), true, batch.Count), course, ct);
    });
}
