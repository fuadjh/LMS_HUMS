using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure.Identity;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class LmsExamDesign
{
    private IQueryable<ExamDesignGrant> Mine()=>data.Read<ExamDesignGrant>().Where(g=>g.UserId==access.ActorId &&
        data.Read<Faculty>().Any(f=>f.Id==g.FacultyId && f.Active));
    public async Task<ExamDesignStaffHome> StaffHome(CancellationToken ct)
    {
        if(!Enabled)return new(false,false,[]);
        await access.Load(ct);
        var roles=await Mine().ToArrayAsync(ct); var office=roles.Where(r=>r.Role==(int)ExamDesignRole.Office).Select(r=>r.FacultyId).ToArray();
        var center=roles.Where(r=>r.Role==(int)ExamDesignRole.Center).Select(r=>r.FacultyId).ToArray();
        if(office.Length==0 && center.Length==0)return new(false,false,[]);
        var q=await (from r in data.Read<ExamDesignDraft>()
                     join c in data.Read<CatalogCourse>() on r.CourseId equals c.Id
                     join o in data.Read<Offering>() on r.OfferingId equals o.Id
                     join t in data.Read<Term>() on o.TermId equals t.Id
                     where r.Mode==(int)ExamDesignMode.Center && r.State!=(int)ExamDesignState.Draft &&
                        (office.Contains(c.FacultyId) || (center.Contains(c.FacultyId) && r.State!=(int)ExamDesignState.Faculty))
                     orderby r.CreatedUtc descending select new {r,o.GroupCode,c.Title,t.Year,t.Season}).Take(200).ToArrayAsync(ct);
        return new(office.Length>0,center.Length>0,q.Select(x=>new ExamDesignRow(x.r.Id,x.r.OfferingId,x.Title,x.GroupCode,LmsError.Season(x.Season)+" "+x.Year,x.r.Title,
            x.r.CreatedUtc,x.r.StartsUtc,(ExamDesignMode)x.r.Mode,(ExamDesignState)x.r.State,(ExamDesignHeld)x.r.Held,x.r.Count)).ToArray());
    }
    public async Task<ExamDesignGrantRow[]> Grants(Guid faculty,CancellationToken ct)
    {
        DemandEnabled();await access.AsPlatform(ct);
        return await (from g in data.Read<ExamDesignGrant>() join u in data.Read<ApplicationUser>() on g.UserId equals u.Id
            join f in data.Read<Faculty>() on g.FacultyId equals f.Id where g.FacultyId==faculty orderby u.DisplayName
            select new ExamDesignGrantRow(u.Id,u.DisplayName,f.Id,f.Title,(ExamDesignRole)g.Role,u.IsActive && f.Active)).Take(300).ToArrayAsync(ct);
    }
    public Task<bool> Grant(ExamDesignAccessGrant input,CancellationToken ct)=>Write(async()=>
    {
        DemandEnabled(); await using var tx=await data.Transaction(ct);await access.AsPlatform(ct);
        if(!Enum.IsDefined(input.Role)||input.UserId==Guid.Empty||input.FacultyId==Guid.Empty)throw LmsError.Invalid("حساب، دانشکده و نقش معتبر لازم است.");
        int n=(int)input.Role;
        var row=await data.Db.Set<ExamDesignGrant>().SingleOrDefaultAsync(x=>x.UserId==input.UserId && x.FacultyId==input.FacultyId && x.Role==n,ct);
        if(input.Active && row is null)
        {
            if(!await data.Read<ApplicationUser>().AnyAsync(u=>u.Id==input.UserId && u.IsActive,ct)||!await data.Read<Faculty>().AnyAsync(f=>f.Id==input.FacultyId&&f.Active,ct))throw LmsError.Missing();
            data.Db.Add(new ExamDesignGrant{UserId=input.UserId,FacultyId=input.FacultyId,Role=n});
        }
        if(!input.Active && row is not null)data.Db.Remove(row);
        return await data.Finish(tx,true,input.FacultyId,ct);
    });
    private async Task<(ExamDesignDraft Row,OfferingInfo Offering)> StaffExam(Guid id,ExamDesignRole role,bool editing,CancellationToken ct)
    {
        DemandEnabled(); await access.Load(ct);
        if(!Enum.IsDefined(role))throw LmsError.Denied();
        var r=await (editing?data.Db.Set<ExamDesignDraft>():data.Read<ExamDesignDraft>()).SingleOrDefaultAsync(x=>x.Id==id && x.Mode==(int)ExamDesignMode.Center && x.State!=(int)ExamDesignState.Draft,ct)??throw LmsError.Missing();
        var o=await access.Offering(r.OfferingId,ct);
        if(!await Mine().AnyAsync(g=>g.Role==(int)role && g.FacultyId==o.Course.FacultyId,ct))throw LmsError.Missing();
        if(role==ExamDesignRole.Center && r.State==N(ExamDesignState.Faculty))throw LmsError.Missing();
        data.Resource(id);return(r,o);
    }
    private ExamDesignStaffCase StaffDto(ExamDesignDraft r,OfferingInfo o,ExamDesignRole role)
    {
        var actions=new List<string>();
        if(role==ExamDesignRole.Office)
        {
            if(r.State==N(ExamDesignState.Faculty))
            {actions.Add("schedule"); if(r.RosterCount>0 && History(r).RosterIssue is null)actions.Add("forward");}
            if((r.State is 3 or 4 or 5) && r.Held==0){actions.Add("cancel");}
            if(r.State==N(ExamDesignState.Finalized) && r.Held==0 && r.StartsUtc is { } s && s<=data.Now)
            {actions.Add("held");actions.Add("not-held");}
        }
        else if(r.State==N(ExamDesignState.Center))
        {
            if(!r.QuestionApproved){actions.Add("approve-questions");actions.Add("return-questions");}
            if(!r.RosterApproved && r.RosterCount>0){actions.Add("approve-roster");actions.Add("return-roster");}
        }
        return new(Row(r,o),r.Revision,r.QuestionApproved,r.RosterApproved,r.RosterCount,actions.ToArray(),History(r).Trail,History(r).RosterIssue);
    }
    public async Task<ExamDesignStaffCase> Case(Guid exam,ExamDesignRole role,CancellationToken ct)
    {var(r,o)=await StaffExam(exam,role,false,ct);return StaffDto(r,o,role);}
    public async Task<ExamDesignVisibleQuestion[]> CenterQuestions(Guid exam,CancellationToken ct)
    {
        var(r,_)=await StaffExam(exam,ExamDesignRole.Center,false,ct);
        if(r.State is not (4 or 5))throw LmsError.Denied();
        return Body(r).Items.Select((q,i)=>ExamDesignRules.Visible(q,i+1)).ToArray();
    }
    public async Task<ExamDesignKeyLine[]> Keys(Guid exam,ExamDesignRole role,CancellationToken ct)
    {
        var(r,_)=await StaffExam(exam,role,false,ct);
        if(r.State!=N(ExamDesignState.Finalized) && !(role==ExamDesignRole.Center && r.State==N(ExamDesignState.Center)))throw LmsError.Denied();
        return ExamKeys(r).Select((k,i)=>new ExamDesignKeyLine(i+1,k)).ToArray();
    }
    public async Task<ExamDesignRosterLine[]> Roster(Guid exam,ExamDesignRole role,CancellationToken ct)
    {
        var(r,_)=await StaffExam(exam,role,false,ct);
        return r.Roster is {Length:>0} bytes?crypto.Open<ExamDesignRosterLine[]>("roster",r.Id,r.OfferingId,r.OwnerId,bytes):[];
    }
    public Task<ExamDesignStaffCase> AttachRoster(Guid exam,ExamDesignRosterSwap input,CancellationToken ct)=>Write(async()=>
    {
        // Parse after an access check, but outside the write transaction; re-check scope/revision before storing.
        var(start,_)=await StaffExam(exam,ExamDesignRole.Office,false,ct);
        Rev(start.Revision,input.ExpectedRevision);
        if(start.State!=N(ExamDesignState.Faculty))throw LmsError.Denied();
        var rows=ExamDesignOfficeFiles.Roster(input.Bytes,ct);
        await using var tx=await data.Transaction(ct);
        var(r,o)=await StaffExam(exam,ExamDesignRole.Office,true,ct);Rev(r.Revision,input.ExpectedRevision);
        if(r.State!=N(ExamDesignState.Faculty))throw LmsError.Denied();
        r.Roster=crypto.Pack("roster",r.Id,r.OfferingId,r.OwnerId,rows);r.RosterCount=rows.Length;r.RosterApproved=false;
        r.Revision=Guid.NewGuid(); Log(r,"فهرست داوطلبان به‌روزرسانی شد",j=>j with{RosterIssue=null});
        return await data.Finish(tx,StaffDto(r,o,ExamDesignRole.Office),exam,ct);
    });
    public Task<ExamDesignStaffCase> StaffAct(Guid exam,ExamDesignRole role,ExamDesignStaffAction input,CancellationToken ct)=>Write(async()=>
    {
        await using var tx=await data.Transaction(ct);
        var(r,o)=await StaffExam(exam,role,true,ct);Rev(r.Revision,input.ExpectedRevision);
        if(!StaffDto(r,o,role).Actions.Contains(input.Action,StringComparer.Ordinal))throw LmsError.Denied();
        switch(input.Action)
        {
            case "schedule":
                var time=input.StartsUtc??throw LmsError.Invalid("زمان معتبر ثبت کنید.");time=LmsError.Instant(time);
                r.Deferred|=r.StartsUtc is { } prior && time>prior;
                r.StartsUtc=time;Log(r,r.Deferred?"زمان برگزاری جابه‌جا شد · تعویق":"زمان برگزاری ثبت شد");break;
            case "forward":r.State=N(ExamDesignState.Center);Log(r,"پرونده به مرکز آزمون ارسال شد");break;
            case "cancel":r.State=N(ExamDesignState.Cancelled);r.Held=(int)ExamDesignHeld.NotHeld;Log(r,"آزمون لغو شد");break;
            case "held":r.Held=(int)ExamDesignHeld.Held;Log(r,"دایره ثبت کرد: برگزار شد");break;
            case "not-held":r.Held=(int)ExamDesignHeld.NotHeld;Log(r,"دایره ثبت کرد: برگزار نشد");break;
            case "approve-questions":r.QuestionApproved=true;Log(r,"مرکز سؤال‌ها را تأیید کرد");break;
            case "approve-roster":r.RosterApproved=true;Log(r,"مرکز فهرست را تأیید کرد");break;
            case "return-questions":
                string qnote=LmsError.Text(input.Note,1200);
                r.QuestionApproved=false;r.State=N(ExamDesignState.Draft);Log(r,"مرکز، سؤال‌ها را برای اصلاح به استاد بازگرداند",j=>j with{QuestionIssue=qnote});break;
            case "return-roster":
                string rn=LmsError.Text(input.Note,1200);
                r.RosterApproved=false;r.State=N(ExamDesignState.Faculty);Log(r,"مرکز، فهرست را برای اصلاح به دایره بازگرداند",j=>j with{RosterIssue=rn});break;
            default:throw LmsError.Invalid("اقدام ناشناخته است.");
        }
        if(r.State==N(ExamDesignState.Center) && r.QuestionApproved && r.RosterApproved){r.State=N(ExamDesignState.Finalized);Log(r,"تأیید سؤال و فهرست · پرونده نهایی شد");}
        r.Revision=Guid.NewGuid(); return await data.Finish(tx,StaffDto(r,o,role),exam,ct);
    });
    public async Task<byte[]> CenterWord(Guid exam,CancellationToken ct)
    {
        var(r,_)=await StaffExam(exam,ExamDesignRole.Center,false,ct);
        if(r.State!=N(ExamDesignState.Finalized) || !r.QuestionApproved || !r.RosterApproved)throw LmsError.Denied();
        var path=config["ExamDesign:WordTemplatePath"]; var hash=config["ExamDesign:WordTemplateSha256"]?.Trim();
        if(string.IsNullOrWhiteSpace(path)||!Path.IsPathFullyQualified(path)||hash is not {Length:64})throw LmsError.Conflict("مدیر سامانه باید DOCX خالی مصوب و SHA-256 را برای صدور تنظیم کند.");
        byte[] bytes;
        try
        {
            await using var file=File.OpenRead(path);
            if(file.Length is <=0 or >ExamDesignRules.MaxFile)throw LmsError.Invalid("اندازهٔ قالب مصوب نامعتبر است.");
            bytes=new byte[(int)file.Length]; await file.ReadExactlyAsync(bytes,ct);
            if(file.Length!=bytes.Length)throw LmsError.Invalid("قالب در حال تغییر است.");
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException)
        {throw LmsError.Conflict("قالب مصوب روی API قابل خواندن نیست.");}
        if(!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)),hash,StringComparison.OrdinalIgnoreCase))throw LmsError.Conflict("بایت‌های قالب با هش ثبت‌شده مطابق نیست.");
        var f=Body(r,true);
        ExamDesignRules.ReadyCenterPaper(f);
        if(f.DefaultQuestionSeconds is { } seconds)
            foreach(var q in f.Items)q.Seconds??=seconds;
        return ExamDesignOfficeFiles.Export(bytes,f.Items,ct,strictFour:f.CenterPaperVersion==ExamDesignCenterPaper.FourChoice);
    }
}
