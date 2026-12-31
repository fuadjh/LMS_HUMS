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

    public async Task<ExamBankCourse[]> BankCourses(CancellationToken ct)
    {
        DemandEnabled();
        await access.AsTeacher(LmsPermissions.Teach, ct);
        var canManage = access.HasTeacher(LmsPermissions.Content);
        return await BankScope().OrderBy(c => c.Title).ThenBy(c => c.Id)
            .Select(c => new ExamBankCourse(c.Id, c.Code, c.Title, canManage)).ToArrayAsync(ct);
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
            return new ExamBankEntry(row.Id, BankRevision(row), q.Title, ExamDesignRules.Plain(q.Stem), q.Topic, q.Level, row.RetiredUtc);
        }).ToArray(), page, rows.Length > PageSize, parts.Count);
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
        q.Title = input.Title; q.Stem = input.Stem; q.Topic = input.Topic; q.Level = input.Level;
        q.Options = input.Options; q.Key = input.Key;
        ExamDesignRules.ValidateQuestion(q);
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
