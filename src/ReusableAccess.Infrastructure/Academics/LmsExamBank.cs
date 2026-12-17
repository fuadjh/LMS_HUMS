using System.Security.Cryptography;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Hums.ExamBank;
using Microsoft.EntityFrameworkCore;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure.Identity;

namespace ReusableAccess.Infrastructure.Academics;

public interface ILmsExamBank
{
    Task<ExamBankCourse[]> Courses(CancellationToken ct);
    Task<ExamBankPage> List(Guid course, int page, CancellationToken ct);
    Task<ExamQuestionEdit> Read(Guid course, Guid id, CancellationToken ct);
    Task<Guid> Create(Guid course, ExamQuestionEdit input, CancellationToken ct);
    Task<Guid> Update(Guid course, Guid id, ExamQuestionEdit input, CancellationToken ct);
    Task<Guid> Move(Guid course, Guid id, ExamQuestionMove input, CancellationToken ct);
    Task<ExamWordPreview> PreviewWord(Guid course, ExamWordInput input, CancellationToken ct);
    Task<int> CommitWord(Guid course, ExamWordInput input, CancellationToken ct);
    Task<ExamStaffGrantInfo[]> StaffGrants(Guid faculty, CancellationToken ct);
    Task<Guid> SetStaffGrant(ExamStaffGrantEdit input, CancellationToken ct);
    Task<ExamStaffScope[]> OwnStaffScopes(CancellationToken ct);
}

internal sealed class LmsExamBank(LmsData data, LmsAccess access, BankProtection crypto) : ILmsExamBank
{
    private const int PageSize = 20, BankLimit = 2000;
    private IQueryable<CatalogCourse> EligibleCourses(Guid teacher) =>
        from c in data.Read<CatalogCourse>()
        join f in data.Read<Faculty>() on c.FacultyId equals f.Id
        where c.Active && f.Active && data.Read<Offering>().Any(o => o.CourseId == c.Id && o.LeadId == teacher)
        select c;

    public async Task<ExamBankCourse[]> Courses(CancellationToken ct)
    {
        await access.AsTeacher(LmsPermissions.Teach,ct);
        return await EligibleCourses(access.ActorId).OrderBy(c => c.Title).ThenBy(c => c.Id)
            .Select(c => new ExamBankCourse(c.Id,c.Title,c.Code)).ToArrayAsync(ct);
    }
    private async Task<(Actor Actor, BankOwner Owner)> DemandCourse(Guid course, CancellationToken ct)
    {
        await access.AsTeacher(LmsPermissions.Teach,ct);
        var teacher = access.ActorId;
        if (!await EligibleCourses(teacher).AnyAsync(c => c.Id == course,ct)) throw LmsError.Missing();
        data.Resource(course);
        return (new Actor(teacher,true,true,new HashSet<Guid>{course},[]),new BankOwner(teacher,course));
    }
    private static IQueryable<ExamBankQuestion> Scoped(IQueryable<ExamBankQuestion> q, BankOwner owner) =>
        q.Where(x => x.TeacherId == owner.TeacherId && x.CourseId == owner.CourseId);
    private IQueryable<ExamBankQuestion> Tracked(BankOwner owner) => Scoped(data.Db.Set<ExamBankQuestion>(),owner);
    private IQueryable<ExamBankQuestion> ReadOnly(BankOwner owner) => Scoped(data.Read<ExamBankQuestion>(),owner);
    private (QuestionContent Content, int Answer, Difficulty? Difficulty) Open(Actor actor, BankOwner owner, ExamBankQuestion q)
    {
        try { return crypto.Open(actor,new(q.Id,owner,q.ProtectedBody,q.ProtectedAnswer)); }
        catch (Exception ex) when (ex is CryptographicException or JsonException or ArgumentException)
        { throw new ReusableAccess.Application.Errors.UseCaseException(503,"بانک سؤال قابل بازیابی نیست؛ تنظیم کلیدها را با مدیر سامانه بررسی کنید."); }
    }
    private static void Apply(ExamBankQuestion row, ProtectedQuestion encrypted)
    { row.ProtectedBody = encrypted.Body; row.ProtectedAnswer = encrypted.Answer; row.Revision = Guid.NewGuid(); }

    public async Task<ExamBankPage> List(Guid course, int page, CancellationToken ct)
    {
        var (actor,owner) = await DemandCourse(course,ct);
        var q = ReadOnly(owner);
        int total = await q.CountAsync(ct);
        page = Math.Clamp(page,1,Math.Max(1,(total + PageSize - 1) / PageSize));
        var rows = await q.OrderBy(x => x.Position).ThenBy(x => x.Id).Skip((page-1)*PageSize).Take(PageSize).ToArrayAsync(ct);
        return new(page,total,rows.Select(row =>
        {
            var item = Open(actor,owner,row);
            return new ExamBankRow(row.Id,row.Revision,row.Position,item.Content.Stem,(ExamDifficulty?)item.Difficulty);
        }).ToArray());
    }
    public async Task<ExamQuestionEdit> Read(Guid course, Guid id, CancellationToken ct)
    {
        var (actor,owner) = await DemandCourse(course,ct);
        var row = await ReadOnly(owner).SingleOrDefaultAsync(x => x.Id == id,ct) ?? throw LmsError.Missing();
        var (content,answer,difficulty) = Open(actor,owner,row);
        data.Resource(id);
        return new()
        {
            ExpectedRevision = row.Revision, Stem = content.Stem, Options = content.OptionSlots.ToArray(), CorrectOption = answer,
            Difficulty = (ExamDifficulty?)difficulty, Title = content.Title, Seconds = content.Seconds,
            Source = content.Source, Explanation = content.Explanation
        };
    }

    private static string? Optional(string? text, int limit) => LmsError.Text(text,limit,true) is { Length: > 0 } t ? t : null;
    private static QuestionContent Content(ExamQuestionEdit input)
    {
        if (input.Options is not { Length: >= 4 and <= 20 }) throw LmsError.Invalid("بین چهار تا بیست جایگاه گزینه لازم است.");
        var stem = RichBody.Text(input.Stem,12_000);
        // Exam-private media ACL and a protected storage area are not part of this migration.
        if (RichDocument.IsRich(stem) && (stem.Length > 12_000 || RichDocument.Read(stem,12_000,false,out _,out _).Descendants("img").Any()))
            throw LmsError.Invalid("بارگذاری تصویر در بانک سؤال هنوز فعال نیست یا متن قالب‌دار بیش از حد طولانی است.");
        return new(stem,input.Options.Select(x => Optional(x,4000)).ToArray(),Optional(input.Title,500),input.Seconds,
            source: Optional(input.Source,4000),explanation: Optional(input.Explanation,12_000));
    }
    private ProtectedQuestion Seal(Actor actor, BankOwner owner, Guid id, ExamQuestionEdit input)
    {
        try { return crypto.Seal(actor,owner,id,Content(input),input.CorrectOption,(Difficulty?)input.Difficulty); }
        catch (ArgumentException) { throw LmsError.Invalid("تنه، گزینه‌ها، زمان یا کلید سؤال معتبر نیست. یک گزینهٔ پر را به‌عنوان پاسخ تعیین کنید."); }
        catch (Exception ex) when (ex is CryptographicException or XmlException or FormatException)
        { throw new ReusableAccess.Application.Errors.UseCaseException(503,"حفاظت از سؤال کامل نشد؛ چیزی ثبت نشده است."); }
    }
    private static void Revision(ExamBankQuestion row, Guid? expected)
    {
        if (expected is null || expected != row.Revision) throw LmsError.Conflict("نسخهٔ سؤال تغییر کرده است؛ فهرست را تازه‌سازی کنید.");
    }
    private async Task<T> Mutate<T>(Func<Task<T>> action)
    {
        try { return await action(); }
        catch (DbUpdateConcurrencyException) { throw LmsError.Conflict("سؤال هم‌زمان تغییر کرده است؛ صفحه را تازه‌سازی کنید."); }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 1205)
        { throw LmsError.Conflict("عملیات هم‌زمان انجام شد؛ صفحه را تازه‌سازی و دوباره بررسی کنید."); }
    }
    private async Task<int> ReservePositions(BankOwner owner, int amount, CancellationToken ct)
    {
        var query = ReadOnly(owner);
        int last = await query.MaxAsync(q => (int?)q.Position,ct) ?? 0;
        if (amount <= 0 || last > BankLimit-amount) throw LmsError.Invalid($"سقف بانک {BankLimit} سؤال است یا سؤال قابل ثبت وجود ندارد.");
        return last;
    }
    public Task<Guid> Create(Guid course, ExamQuestionEdit input, CancellationToken ct) => Mutate(async () =>
    {
        if (input.ExpectedRevision is not null) throw LmsError.Invalid("درخواست افزودن سؤال نباید نسخهٔ قبلی داشته باشد.");
        await using var tx = await data.Transaction(ct);
        var (actor,owner) = await DemandCourse(course,ct);
        int last = await ReservePositions(owner,1,ct);
        var row = NewQuestion(actor,owner,last+1,input);
        data.Db.Add(row);
        return await data.Finish(tx,row.Id,row.Id,ct);
    });
    private ExamBankQuestion NewQuestion(Actor actor, BankOwner owner, int position, ExamQuestionEdit input)
    {
        var row = new ExamBankQuestion { Id = Guid.NewGuid(), TeacherId = owner.TeacherId, CourseId = owner.CourseId, Position = position };
        Apply(row,Seal(actor,owner,row.Id,input));
        return row;
    }
    public Task<Guid> Update(Guid course, Guid id, ExamQuestionEdit input, CancellationToken ct) => Mutate(async () =>
    {
        await using var tx = await data.Transaction(ct);
        var (actor,owner) = await DemandCourse(course,ct);
        var row = await Tracked(owner).SingleOrDefaultAsync(x => x.Id == id,ct) ?? throw LmsError.Missing();
        Revision(row,input.ExpectedRevision);
        Apply(row,Seal(actor,owner,id,input));
        return await data.Finish(tx,id,id,ct);
    });
    public Task<Guid> Move(Guid course, Guid id, ExamQuestionMove input, CancellationToken ct) => Mutate(async () =>
    {
        if (input.Direction is not (-1 or 1)) throw LmsError.Invalid("جهت جابه‌جایی نامعتبر است.");
        await using var tx = await data.Transaction(ct);
        var (_,owner) = await DemandCourse(course,ct);
        var row = await Tracked(owner).SingleOrDefaultAsync(x => x.Id == id,ct) ?? throw LmsError.Missing();
        Revision(row,input.ExpectedRevision);
        var q = Tracked(owner);
        var other = input.Direction == -1 ? await q.Where(x => x.Position < row.Position).OrderByDescending(x => x.Position).ThenByDescending(x => x.Id).FirstOrDefaultAsync(ct)
                                          : await q.Where(x => x.Position > row.Position).OrderBy(x => x.Position).ThenBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (other is not null)
        {
            (row.Position,other.Position) = (other.Position,row.Position);
            row.Revision = Guid.NewGuid(); other.Revision = Guid.NewGuid();
        }
        return await data.Finish(tx,id,id,ct);
    });

    public async Task<ExamWordPreview> PreviewWord(Guid course, ExamWordInput input, CancellationToken ct)
    {
        await DemandCourse(course,ct);
        return ExamWordReader.Inspect(input.File,ct).Preview;
    }
    public async Task<int> CommitWord(Guid course, ExamWordInput input, CancellationToken ct)
    {
        await DemandCourse(course,ct);
        var parsed = ExamWordReader.Inspect(input.File,ct);
        if (input.PreviewHash != parsed.Preview.Hash || !parsed.Preview.CanCommit)
            throw LmsError.Invalid("فایل با پیش‌نمایش منطبق نیست یا خطای مانع ثبت دارد.");
        return await Mutate(async () =>
        {
            await using var tx = await data.Transaction(ct);
            var (actor,owner) = await DemandCourse(course,ct);
            var last = await ReservePositions(owner,parsed.Questions.Count,ct);
            foreach (var item in parsed.Questions)
            {
                ct.ThrowIfCancellationRequested();
                data.Db.Add(NewQuestion(actor,owner,++last,item));
            }
            return await data.Finish(tx,parsed.Questions.Count,course,ct);
        });
    }

    public async Task<ExamStaffGrantInfo[]> StaffGrants(Guid faculty, CancellationToken ct)
    {
        await access.AsPlatform(ct);
        data.Resource(faculty);
        return await (from g in data.Read<ExamStaffGrant>()
                     join u in data.Read<ApplicationUser>() on g.UserId equals u.Id
                     join f in data.Read<Faculty>() on g.FacultyId equals f.Id
                     where g.FacultyId == faculty orderby u.DisplayName, u.Id, g.Role
                     select new ExamStaffGrantInfo(g.Id,u.Id,u.DisplayName,f.Id,f.Title,(ExamStaffRole)g.Role,g.Active)).ToArrayAsync(ct);
    }
    public Task<Guid> SetStaffGrant(ExamStaffGrantEdit input, CancellationToken ct) => Mutate(async () =>
    {
        await using var tx = await data.Transaction(ct);
        await access.AsPlatform(ct);
        if (!Enum.IsDefined(input.Role) || input.UserId == Guid.Empty || input.FacultyId == Guid.Empty)
            throw LmsError.Invalid("حساب، دانشکده و نقش معتبر لازم‌اند.");
        if (input.Active && (!await data.Read<ApplicationUser>().AnyAsync(u => u.Id == input.UserId && u.IsActive,ct) ||
            !await data.Read<Faculty>().AnyAsync(f => f.Id == input.FacultyId && f.Active,ct))) throw LmsError.Missing();
        int role = (int)input.Role;
        var row = await data.Db.Set<ExamStaffGrant>().SingleOrDefaultAsync(x => x.UserId == input.UserId && x.FacultyId == input.FacultyId && x.Role == role,ct);
        if (row is null)
        {
            if (!input.Active) throw LmsError.Missing();
            row = new() { Id = Guid.NewGuid(), UserId = input.UserId, FacultyId = input.FacultyId, Role = role };
            data.Db.Add(row);
        }
        row.Active = input.Active;
        return await data.Finish(tx,row.Id,row.Id,ct);
    });
    public async Task<ExamStaffScope[]> OwnStaffScopes(CancellationToken ct)
    {
        var user = await access.Load(ct);
        return await (from g in data.Read<ExamStaffGrant>()
                      join f in data.Read<Faculty>() on g.FacultyId equals f.Id
                      where g.UserId == user.Id && g.Active && f.Active orderby f.Title, g.Role
                      select new ExamStaffScope(f.Id,f.Title,(ExamStaffRole)g.Role)).ToArrayAsync(ct);
    }
}
