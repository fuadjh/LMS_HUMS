using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class LmsExamDesign(LmsData data,LmsAccess access,LmsOfferings offerings,
    ExamDesignProtection crypto,ExamDesignAi ai,IConfiguration config) : IExamDesign
{
    private bool Enabled => config.GetValue<bool>("ExamDesign:Enabled");
    private void DemandEnabled() { if (!Enabled) throw LmsError.Missing(); }
    private const int PageSize=20;
    private static int N(ExamDesignState s)=>(int)s;
    private static int N(ExamDesignMode s)=>(int)s;
    private async Task<OfferingInfo> Teacher(Guid offering, bool write, CancellationToken ct)
    {
        DemandEnabled();
        var info=write?await offerings.Editable(offering,LmsPermissions.Content,ct):await access.Offering(offering,ct);
        if(!write)await access.AsTeacher(LmsPermissions.Teach,ct);
        if(info.Offering.LeadId!=access.ActorId)throw LmsError.Denied();
        return info;
    }
    private static void Rev(Guid actual,Guid? expected){if(actual!=expected)throw LmsError.Conflict("نسخه تغییر کرده است؛ ابتدا بازخوانی کنید. چیزی ثبت نشد.");}
    private static string TermLabel(OfferingInfo info)=>LmsError.Season(info.Term.Season)+" "+info.Term.Year;
    private async Task<T> Write<T>(Func<Task<T>> f)
    {
        try{return await f();}
        catch(DbUpdateConcurrencyException){throw LmsError.Conflict("تغییر هم‌زمان؛ ابتدا بازخوانی کنید.");}
        catch(SqlException ex) when(ex.Number==1205){throw LmsError.Conflict("عملیات هم‌زمان؛ پیش از تکرار وضعیت را بررسی کنید.");}
    }
    private IQueryable<ExamDesignBankItem> OwnBank(Guid course)=>data.Read<ExamDesignBankItem>().Where(x=>x.CourseId==course && x.OwnerId==access.ActorId && x.RetiredUtc==null);
    private IQueryable<ExamDesignDraft> Own(IQueryable<ExamDesignDraft> q,Guid offering)=>q.Where(x=>x.OfferingId==offering && x.OwnerId==access.ActorId);
    private async Task<ExamDesignDraft> OwnExam(Guid offering,Guid id,bool tracking,CancellationToken ct)=>
        await Own(tracking?data.Db.Set<ExamDesignDraft>():data.Read<ExamDesignDraft>(),offering).SingleOrDefaultAsync(x=>x.Id==id,ct)??throw LmsError.Missing();
    private ExamDesignForm Body(ExamDesignDraft row,bool includeKey=false)
    {
        var f=crypto.Open<ExamDesignForm>("draft",row.Id,row.OfferingId,row.OwnerId,row.Body);
        if(includeKey)
        {
            var keys=ExamKeys(row); for(int i=0;i<keys.Length;i++)f.Items[i].Key=keys[i]==0?null:keys[i];
        }
        f.StartsUtc=row.StartsUtc; f.LastStartUtc=row.LastStartUtc; f.ExpectedRevision=row.Revision;
        return f;
    }
    private int[] ExamKeys(ExamDesignDraft row)
    {
        var key=crypto.Open<int[]>("draft-key",row.Id,row.OfferingId,row.OwnerId,row.Answer);
        if(key.Length!=row.Count)throw LmsError.Conflict("تعداد کلید و سؤال برابر نیست.");return key;
    }
    private void Protect(ExamDesignDraft row,ExamDesignForm form)
    {
        row.Answer=crypto.Pack("draft-key",row.Id,row.OfferingId,row.OwnerId,form.Items.Select(q=>form.Mode==ExamDesignMode.Written?0:q.Key!.Value).ToArray());
        row.Body=crypto.Pack("draft",row.Id,row.OfferingId,row.OwnerId,new ExamDesignForm{
            Id=row.Id, Mode=form.Mode, Title=form.Title, Description=form.Description, ArchiveNote=form.ArchiveNote, StartsUtc=form.StartsUtc,
            LastStartUtc=form.LastStartUtc, EndsUtc=form.EndsUtc, Minutes=form.Minutes, Timing=form.Timing, CanGoBack=form.CanGoBack,
            DefaultQuestionSeconds=form.DefaultQuestionSeconds,AutoPublishResults=form.AutoPublishResults,ScoreScale=form.ScoreScale,TargetPoints=form.TargetPoints,
            CenterPaperVersion=form.CenterPaperVersion, Items=form.Items.Select(q=>Clone(q,false)).ToArray()});
    }
    private static ExamDesignQuestion Clone(ExamDesignQuestion q,bool key=true,bool newId=false)=>new()
    {
        Id=newId?Guid.NewGuid():q.Id, OriginalNumber=q.OriginalNumber, BankId=q.BankId, Title=q.Title, Stem=q.Stem, Options=q.Options.ToArray(),
        Key=key?q.Key:null, Level=q.Level, Topic=q.Topic, WordLabel=q.WordLabel, Points=q.Points, Bloom=q.Bloom, ScenarioTitle=q.ScenarioTitle, Scenario=q.Scenario, KeepScenarioTogether=q.KeepScenarioTogether,
        BankCluster=q.BankCluster,ClusterSize=q.ClusterSize,Seconds=q.Seconds, Source=q.Source,Rationale=q.Rationale,TeacherEvidence=q.TeacherEvidence,Weight=q.Weight,Penalty=q.Penalty,Ai=q.Ai,AiReviewed=q.AiReviewed,BankOrigin=q.BankOrigin
    };
    private ExamDesignQuestion BankBody(ExamDesignBankItem x,bool key=false)
    {
        var q=crypto.Open<ExamDesignQuestion>("bank",x.Id,x.CourseId,x.OwnerId,x.Body);
        if(key)q.Key=crypto.Open<int[]>("bank-key",x.Id,x.CourseId,x.OwnerId,x.Answer).Single();
        q.BankId=x.Id;q.Level=(ExamDesignLevel?)x.Level;
        return q;
    }
    private ExamDesignBankItem NewBankItem(ExamDesignQuestion q,Guid course,Guid? origin,Guid? entryId=null)
    {
        var id=entryId??Guid.NewGuid();
        var bankForm=Clone(q,false);bankForm.Points=null; // Baram belongs to a placement in an exam.
        return new(){Id=id,CourseId=course,OwnerId=access.ActorId,OriginExamId=origin,Level=(int?)q.Level,CreatedUtc=data.Now,
            Body=crypto.Pack("bank",id,course,access.ActorId,bankForm), Answer=crypto.Pack("bank-key",id,course,access.ActorId,new[]{q.Key!.Value})};
    }
    private ExamDesignRow Row(ExamDesignDraft r,OfferingInfo o)=>new(r.Id,r.OfferingId,o.Course.Title,o.Offering.GroupCode,TermLabel(o),r.Title,
        r.CreatedUtc,r.StartsUtc,(ExamDesignMode)r.Mode,(ExamDesignState)r.State,(ExamDesignHeld)r.Held,r.Count);
    private ExamDesignDetail Detail(ExamDesignDraft r,OfferingInfo o)
    {
        var history=History(r);
        var editable=access.HasTeacher(LmsPermissions.Content) && o.Offering.Active && !AcademicRules.IsClosed(o.Term,data.Now);
        return new(Row(r,o),Body(r,true),r.QuestionApproved,r.RosterApproved,history.QuestionIssue,history.Trail)
        {
            CanRevise=CanRevise(r) && editable,
            CanWithdrawPublication=editable && access.HasTeacher(LmsPermissions.Publish) && BeforeOnlineStart(r,data.Now),
            CanCopy=editable,
            HasResultCycle=r.ResultsCloseUtc.HasValue,
            QuestionRevisions=history.QuestionRevisions ?? []
        };
    }
    private static bool BeforeOnlineStart(ExamDesignDraft r,DateTimeOffset now)=>
        r.Mode==N(ExamDesignMode.Electronic) && r.State==N(ExamDesignState.Published) &&
        r.StartsUtc is { } start && now<start;
    private static bool CanRevise(ExamDesignDraft r)=>r.State==N(ExamDesignState.Draft) && !r.QuestionApproved;
    private sealed record Journal(string? QuestionIssue,string? RosterIssue,ExamDesignTrail[] Trail,
        ExamDesignQuestionRevision[]? QuestionRevisions=null, AnswerSheetPolicy? AnswerSheet=null);
    private Journal History(ExamDesignDraft r)=>r.Trail is {Length:>0}?crypto.Open<Journal>("review",r.Id,r.OfferingId,r.OwnerId,r.Trail):new(null,null,[]);
    private void Log(ExamDesignDraft r,string action,Func<Journal,Journal>? edit=null)
    {
        var b=History(r); if(edit is not null)b=edit(b);
        b=b with { Trail=[..b.Trail.TakeLast(59),new(data.Now,action)] };
        r.Trail=crypto.Pack("review",r.Id,r.OfferingId,r.OwnerId,b);
    }

    public async Task<ExamDesignOfferingPage> OfferingExams(Guid offering, int page, CancellationToken ct)
    {
        if (!Enabled) return new(false, [], 1, false);
        await Teacher(offering, false, ct);
        page = Math.Clamp(page, 1, int.MaxValue / PageSize);
        var electronic = N(ExamDesignMode.Electronic);
        var published = N(ExamDesignState.Published);
        var attempts = data.Read<ExamDesignAttempt>();
        var rows = await Own(data.Read<ExamDesignDraft>(), offering)
            .OrderByDescending(r => r.CreatedUtc).ThenByDescending(r => r.Id)
            .Skip((page - 1) * PageSize).Take(PageSize + 1)
            .Select(r => new ExamDesignOfferingRow(r.Id, r.OfferingId, r.Title, (ExamDesignMode)r.Mode,
                (ExamDesignState)r.State, r.Mode == electronic && r.State == published && r.ResultsCloseUtc.HasValue)
            {
                StartsUtc = r.StartsUtc,
                ParticipantCount = r.Mode == electronic && r.State == published
                    ? (int?)attempts.Count(a => a.ExamId == r.Id) : null
            })
            .ToArrayAsync(ct);
        return new(true, rows.Take(PageSize).ToArray(), page, rows.Length > PageSize);
    }

    public async Task<ExamDesignContext> Context(Guid offering,CancellationToken ct)
    {
        if(!Enabled)return new(false,false,false,"","","");
        var info=await Teacher(offering,false,ct);
        return new(true,ai.Enabled,ai.PdfText,info.Course.Title,info.Offering.GroupCode,TermLabel(info));
    }

    public async Task<ExamDesignHome> Home(Guid offering,CancellationToken ct)
    {
        var context=await Context(offering,ct);
        if(!context.Enabled)return new(false,false,false,"","","",[],[]);
        var self=access.ActorId;
        var list=await (from r in data.Read<ExamDesignDraft>()
                        join o in data.Read<Offering>() on r.OfferingId equals o.Id
                        join c in data.Read<CatalogCourse>() on r.CourseId equals c.Id
                        join t in data.Read<Term>() on o.TermId equals t.Id
                        where r.OwnerId==self && o.LeadId==self
                        orderby (o.Id==offering) descending, r.CreatedUtc descending
                        // The library is a summary: don't materialize protected exam blobs.
                        select new {r.Id,r.OfferingId,CourseTitle=c.Title,o.GroupCode,t.Year,t.Season,
                            r.Title,r.CreatedUtc,r.StartsUtc,r.Mode,r.State,r.Held,r.Count}).Take(300).ToArrayAsync(ct);
        var mapped=list.Select(x=>new ExamDesignRow(x.Id,x.OfferingId,x.CourseTitle,x.GroupCode,LmsError.Season(x.Season)+" "+x.Year,x.Title,
            x.CreatedUtc,x.StartsUtc,(ExamDesignMode)x.Mode,(ExamDesignState)x.State,(ExamDesignHeld)x.Held,x.Count)).ToArray();
        return new(true,context.Ai,context.PdfText,context.Course,context.Group,context.Term,mapped.Where(x=>x.OfferingId==offering).ToArray(),mapped);
    }
    public async Task<ExamDesignBankPage> Bank(Guid offering,string? term,int? difficulty,bool? scenario,string? topic,Guid? origin,int page,CancellationToken ct,string? tab=null)
    {
        var o=await Teacher(offering,false,ct);
        var q=OwnBank(o.Course.Id);
        if(difficulty.HasValue) q=difficulty==0?q.Where(x=>x.Level==null):q.Where(x=>x.Level==difficulty);
        if(origin.HasValue)q=q.Where(x=>x.OriginExamId==origin);
        var rows=await q.OrderByDescending(x=>x.CreatedUtc).ThenBy(x=>x.Id).Take(ExamDesignRules.MaxBank+1).ToArrayAsync(ct);
        if(rows.Length>ExamDesignRules.MaxBank)throw LmsError.Conflict("سقف بازیابی بانک تجاوز کرده است.");
        var query=ExamDesignRules.Norm(ExamDesignRules.Optional(term,140)); var top=ExamDesignRules.Norm(ExamDesignRules.Optional(topic,100));
        page=Math.Clamp(page,1,100);
        if (tab is not null && tab != "none" && (!tab.StartsWith("topic:", StringComparison.Ordinal) || tab.Length > 600))
            throw LmsError.Invalid("تب مبحث معتبر نیست.");
        var active = tab is not null && tab != "none" ? tab[6..] : null;
        var topics = new Dictionary<string, (string Label, int Count)>(StringComparer.Ordinal);
        var result = new List<ExamDesignBankRow>(PageSize + 1);
        int skip = (page - 1) * PageSize, total = 0;
        foreach(var row in rows)
        {
            ct.ThrowIfCancellationRequested();var v=BankBody(row);
            if((scenario.HasValue && scenario!=(v.ScenarioTitle is not null)) || (top!="" && !ExamDesignRules.Norm(v.Topic).Contains(top,StringComparison.Ordinal)) ||
                (query!="" && !ExamDesignRules.Norm(ExamDesignRules.Plain(v.Stem)+" "+string.Join(" ",v.Options)).Contains(query,StringComparison.Ordinal)))continue;
            var norm = ExamDesignRules.Norm(v.Topic);
            var label = norm.Length == 0 ? "بدون مبحث" : v.Topic!;
            var key = norm.Length == 0 ? "none" : "topic:" + norm;
            topics[key] = topics.TryGetValue(key, out var existing) ? (existing.Label, existing.Count + 1) : (label, 1);
            total++;
            if (tab == "none" && norm.Length != 0 || active is not null && norm != active) continue;
            if (skip > 0) { skip--; continue; }
            if (result.Count <= PageSize) result.Add(new(row.Id,v.Stem,v.Level,v.Topic,v.ScenarioTitle,row.OriginExamId) { Origin=v.BankOrigin });
        }
        return new(result.Take(PageSize).ToArray(),page,result.Count>PageSize)
        {
            Total = total,
            Topics = topics.OrderBy(x => x.Key == "none").ThenBy(x => x.Value.Label, StringComparer.Ordinal)
                .Select(x => new ExamDesignBankTopic(x.Key, x.Value.Label, x.Value.Count)).ToArray()
        };
    }
    public async Task<ExamDesignQuestion> BankItem(Guid offering,Guid item,CancellationToken ct)
    {
        var o=await Teacher(offering,false,ct);
        return Clone(BankBody(await OwnBank(o.Course.Id).FirstOrDefaultAsync(x=>x.Id==item,ct)??throw LmsError.Missing(),true),newId:true);
    }
    public async Task<ExamDesignQuestion[]> BankPick(Guid offering,Guid item,CancellationToken ct)
    {
        var info=await Teacher(offering,true,ct);var db=OwnBank(info.Course.Id);
        var row=await db.SingleOrDefaultAsync(x=>x.Id==item,ct)??throw LmsError.Missing();var q=BankBody(row,true);
        if(!q.KeepScenarioTogether)return [BankPlacement(q,offering)];
        var rows=await db.Where(x=>x.OriginExamId==row.OriginExamId).Take(ExamDesignRules.MaxBank+1).ToArrayAsync(ct);
        var group=rows.Select(x=>(R:x,Q:BankBody(x))).Where(x=>x.Q.KeepScenarioTogether && q.BankCluster.HasValue && x.Q.BankCluster==q.BankCluster)
            .OrderBy(x=>x.Q.OriginalNumber).ThenBy(x=>x.R.Id).ToArray();
        if(group.Length!=q.ClusterSize)throw LmsError.Conflict("سناریوی یکپارچه در بانک کامل نیست؛ از بانک آزمون انتخاب کنید.");
        return group.Select(x=>BankPlacement(BankBody(x.R,true),offering)).ToArray();
    }
    public async Task<ExamDesignQuickResult> Quick(Guid offering,ExamDesignQuickInput input,CancellationToken ct)
    {
        var o=await Teacher(offering,true,ct); var need=ExamDesignRules.Quotas(input.Quotas,input.Total);
        if(input.ExcludeIds is not {Length:<=ExamDesignRules.MaxItems})throw LmsError.Invalid("فهرست سؤال‌های فعلی نامعتبر است.");
        var excluded=input.ExcludeIds.ToHashSet();var topic=ExamDesignRules.Norm(ExamDesignRules.Optional(input.Topic,100));
        var rows=await OwnBank(o.Course.Id).Take(ExamDesignRules.MaxBank+1).ToArrayAsync(ct);
        if(rows.Length>ExamDesignRules.MaxBank)throw LmsError.Conflict("سقف بازیابی بانک تجاوز کرده است.");
        var entries=rows.Select(x=>(Row:x,Q:BankBody(x))).ToArray();
        bool Eligible(ExamDesignQuestion q)=>!excluded.Contains(q.BankId!.Value) && (input.IncludeScenarios||q.ScenarioTitle is null) &&
            q.Level is not null && (topic==""||ExamDesignRules.Norm(q.Topic).Contains(topic,StringComparison.Ordinal));
        var chosen=new List<ExamDesignBankItem>();
        // Locked scenario blocks are source-version-bound. A filter or exclusion never silently splits them.
        var groups=entries.Where(x=>x.Q.KeepScenarioTogether && x.Q.ScenarioTitle!=null)
            .Where(x=>x.Q.BankCluster.HasValue).GroupBy(x=>x.Q.BankCluster!.Value).ToArray();
        var singles=entries.Where(x=>!x.Q.KeepScenarioTogether && Eligible(x.Q)).ToArray();
        var available=new int[4]; foreach(var x in singles)available[(int)x.Q.Level!.Value-1]++;
        foreach(var b in groups.OrderBy(_=>RandomNumberGenerator.GetInt32(int.MaxValue)))
        {
            ct.ThrowIfCancellationRequested(); var items=b.ToArray();if(items.Any(x=>!Eligible(x.Q)||x.Q.ClusterSize!=items.Length))continue;
            var take=new int[4];foreach(var x in items)take[(int)x.Q.Level!.Value-1]++;
            if(Enumerable.Range(0,4).Any(i=>take[i]>need[i]) || !Enumerable.Range(0,4).Any(i=>take[i]>0 && available[i]<need[i]))continue;
            chosen.AddRange(items.OrderBy(x=>x.Q.OriginalNumber).ThenBy(x=>x.Row.Id).Select(x=>x.Row));
            for(int i=0;i<4;i++)need[i]-=take[i];
        }
        for(int i=0;i<4;i++)
        {
            var take=singles.Where(x=>(int)x.Q.Level!.Value==i+1).OrderBy(_=>RandomNumberGenerator.GetInt32(int.MaxValue)).Take(need[i]).ToArray();
            chosen.AddRange(take.Select(x=>x.Row));need[i]-=take.Length;
        }
        return new(chosen.Select(x=>BankPlacement(BankBody(x,true),offering)).ToArray(),new(need[0],need[1],need[2],need[3]));
    }
    public async Task<ExamDesignImport> InspectWord(Guid offering,ExamDesignUpload input,CancellationToken ct)
    { await Teacher(offering,true,ct);return ExamDesignOfficeFiles.Import(input.Bytes,ct); }
    public async Task<string> ExtractSource(Guid offering,ExamDesignUpload input,CancellationToken ct)
    { await Teacher(offering,true,ct);return await ai.Extract(input,ct); }
    public async Task<ExamDesignQuestion[]> Suggest(Guid offering,ExamDesignAiInput input,CancellationToken ct)
    {
        await Teacher(offering,true,ct);
        var suggestions = await ai.Generate(input,ct);
        foreach (var q in suggestions) StampAiOrigin(q, offering, ExamBankOrigin.Ai);
        return suggestions;
    }

    public Task<ExamDesignSaved> Save(Guid offering,ExamDesignForm input,CancellationToken ct)=>Write(async ()=>
    {
        if (input.Mode == ExamDesignMode.Bank)
            throw LmsError.Invalid("سؤال مستقل را از تب مدیریت بانک سؤال ثبت کنید.");
        ExamDesignRules.Validate(input);
        await using var tx=await data.Transaction(ct);
        var info=await Teacher(offering,true,ct); var course=info.Course.Id;
        ExamDesignDraft exam;
        ExamDesignForm? priorForm=null;
        if(input.ExpectedRevision.HasValue)
        {
            exam=await OwnExam(offering,input.Id,true,ct);
            Rev(exam.Revision,input.ExpectedRevision);
            if(exam.State!=N(ExamDesignState.Draft) || exam.Mode!=(int)input.Mode || exam.QuestionApproved)
                throw LmsError.Conflict("این نسخه قابل ویرایش نیست؛ برای تغییر مسیر یک پیش‌نویس تازه بسازید.");
            priorForm=Body(exam,true);
            if(History(exam).QuestionIssue is not null)
            {
                if(input.StartsUtc!=priorForm.StartsUtc || input.Minutes!=priorForm.Minutes)
                    throw LmsError.Conflict("در اصلاح سؤال ارجاع‌شده، زمان و مدت اجرایی به قوت خود باقی می‌ماند.");
            }
        }
        else
        {
            if(await data.Read<ExamDesignDraft>().AnyAsync(x=>x.Id==input.Id,ct)) throw LmsError.Conflict("همین طرح قبلاً ثبت شده است؛ فهرست را بازخوانی کنید.");
            exam=new(){Id=input.Id,OfferingId=offering,CourseId=course,OwnerId=access.ActorId,Mode=(int)input.Mode,
                State=N(ExamDesignState.Draft),CreatedUtc=data.Now};
            data.Db.Add(exam);
        }
        ResolveDraftOrigins(input, priorForm, offering);
        // Do not trust a profile supplied by a client; neither an edit nor a refresh can downgrade it.
        input.CenterPaperVersion=input.Mode==ExamDesignMode.Center
            ? priorForm?.CenterPaperVersion??ExamDesignCenterPaper.FourChoice : 0;
        if(input.Mode==ExamDesignMode.Written)
        {
            SaveDraft(exam,input,priorForm);
            return await data.Finish(tx,new ExamDesignSaved(exam.Id,exam.Revision,0,[]),exam.Id,ct);
        }
        var known=await OwnBank(course).Take(ExamDesignRules.MaxBank+1).ToArrayAsync(ct);
        var retiredStems = new HashSet<string>(StringComparer.Ordinal);
        await foreach (var retired in BankRows(course).Where(r => r.RetiredUtc != null).AsAsyncEnumerable().WithCancellation(ct))
            retiredStems.Add(ExamDesignRules.Norm(ExamDesignRules.Plain(BankBody(retired).Stem)));
        var pool=new List<ExamDesignRules.Similar>();
        foreach(var r in known){ct.ThrowIfCancellationRequested();pool.Add(new(BankBody(r,true)));}
        double threshold=config.GetValue<double?>("ExamDesign:SimilarityThreshold")??.85;
        if(!double.IsFinite(threshold)||threshold<.6||threshold>.90)threshold=.85;
        var review=new List<ExamDesignCandidate>();int added=0;
        // Group metadata is generated server-side for each bank import, never trusted from the client.
        var clusters=input.Items.Where(q=>q.KeepScenarioTogether).GroupBy(q=>ExamDesignRules.Norm(q.ScenarioTitle))
            .ToDictionary(g=>g.Key,g=>(Token:Guid.NewGuid(),Size:g.Count()));
        foreach(var (q,index) in input.Items.Select((q,i)=>(q,i+1)))
        {
            ct.ThrowIfCancellationRequested(); var find=new ExamDesignRules.Similar(q);
            var (best,score)=pool.Select(p=>(p,ExamDesignRules.Similarity(find,p))).OrderByDescending(pair=>pair.Item2).FirstOrDefault();
            q.BankId=null;
            if(best is not null && score>=threshold)
            {
                var conflict=ExamDesignRules.Conflict(find,best);
                if(!conflict && score==1)q.BankId=best.Item.BankId;
                review.Add(new(index,best.Item.BankId,conflict?"conflict":score==1?"duplicate":"similar",(int)Math.Round(score*100)));
                continue;
            }
            if (retiredStems.Contains(find.Stem))
            { review.Add(new(index,null,"retired",null));continue; }
            if(pool.Count>=ExamDesignRules.MaxBank)
            { review.Add(new(index,null,"capacity",null));continue; }
            if(q.KeepScenarioTogether)
            { var pair=clusters[ExamDesignRules.Norm(q.ScenarioTitle)]; q.BankCluster=pair.Token; q.ClusterSize=pair.Size; }
            else { q.BankCluster=null; q.ClusterSize=null; }
            var fresh=NewBankItem(q,course,exam.Id);q.BankId=fresh.Id;
            data.Db.Add(fresh);pool.Add(new(q));added++;
        }
        SaveDraft(exam,input,priorForm);
        return await data.Finish(tx,new ExamDesignSaved(exam.Id,exam.Revision,added,review.ToArray()),exam.Id,ct);
    });
    public async Task<ExamDesignDetail> Get(Guid offering,Guid exam,CancellationToken ct)
    {var o=await Teacher(offering,false,ct); return Detail(await OwnExam(offering,exam,false,ct),o);}
    public async Task<ExamDesignDetail> Copy(Guid offering,Guid source,CancellationToken ct)
    {
        var target=await Teacher(offering,true,ct);
        var r=await data.Read<ExamDesignDraft>().SingleOrDefaultAsync(x=>x.Id==source && x.OwnerId==access.ActorId,ct)??throw LmsError.Missing();
        var old=await Teacher(r.OfferingId,false,ct);
        var f=Body(r,true); f.Id=Guid.NewGuid();f.ExpectedRevision=null;f.StartsUtc=null;f.LastStartUtc=null;f.EndsUtc=null;f.AutoPublishResults=false;
        f.Items=f.Items.Select(q=>
        {
            var v=Clone(q,true,true);
            if(target.Course.Id!=old.Course.Id)v.BankId=null;
            if (q.BankOrigin is ExamBankOrigin.Ai or ExamBankOrigin.AiEdited) StampAiOrigin(v,offering,q.BankOrigin);
            return v;
        }).ToArray();
        return new(Row(r,old),f,false,false,null,[]);
    }
    public async Task<ExamDesignPrintable> Print(Guid offering,Guid exam,CancellationToken ct)
    {
        var o=await Teacher(offering,false,ct); var r=await OwnExam(offering,exam,false,ct);var f=Body(r);
        return new(f.Title,o.Course.Title,o.Offering.GroupCode,f.StartsUtc,f.Minutes,f.Description,
            f.Items.Select((q,i)=>ExamDesignRules.Visible(q,i+1)).ToArray());
    }
    public Task<ExamDesignRow> Act(Guid offering,Guid exam,ExamDesignDecision input,CancellationToken ct)=>Write(async()=>
    {
        await using var tx=await data.Transaction(ct); var o=await Teacher(offering,true,ct);
        var r=await OwnExam(offering,exam,true,ct);Rev(r.Revision,input.ExpectedRevision);
        if(input.Action=="unpublish")
        {
            await access.AsTeacher(LmsPermissions.Publish,ct);
            const string unavailable="فقط آزمون آنلاینِ منتشرشده، پیش از زمان آغاز و بدون تلاش داوطلب، قابل بازگشت به پیش‌نویس است.";
            if(!BeforeOnlineStart(r,data.Now))throw LmsError.Conflict(unavailable);
            // The attempt writer uses the same serializable transaction and requires Published.
            if(await data.Read<ExamDesignAttempt>().AnyAsync(a=>a.ExamId==r.Id,ct) || !BeforeOnlineStart(r,data.Now))
                throw LmsError.Conflict(unavailable);
            r.State=N(ExamDesignState.Draft);
            r.ResultsCloseUtc=null;r.AutoPublishResults=false;
            r.Revision=Guid.NewGuid();
            Log(r,"خروج از انتشار آنلاین و بازگشت به پیش‌نویس");
            return await data.Finish(tx,Row(r,o),exam,ct);
        }
        var form=Body(r,input.Action=="publish" || input.Action=="submit" && r.Mode==N(ExamDesignMode.Center));
        if(input.Action=="submit" && r.Mode==N(ExamDesignMode.Center) && r.State==N(ExamDesignState.Draft))
        {
            ExamDesignRules.Ready(form);
            ExamDesignRules.ReadyCenterPaper(form);
            // On a question return, route the amended version straight back to the center.
            r.State=History(r).QuestionIssue is null ? N(ExamDesignState.Faculty):N(ExamDesignState.Center);
            r.QuestionApproved=false;Log(r,"ارسال طرح برای بررسی",j=>j with{QuestionIssue=null});
        }
        else if(input.Action=="publish" && r.Mode==N(ExamDesignMode.Electronic) && r.State==N(ExamDesignState.Draft))
        {
            await access.AsTeacher(LmsPermissions.Publish,ct);
            if(form.AutoPublishResults)await access.AsTeacher(LmsPermissions.Release,ct);
            ExamDesignRules.ReadyOnlinePublication(form);
            r.ResultsCloseUtc=ExamDesignRules.ResultsClose(form);
            r.AutoPublishResults=form.AutoPublishResults;
            if(form.LastStartUtc<=data.Now)throw LmsError.Invalid("مهلت شروع باید پس از زمان جاری باشد.");
            r.State=N(ExamDesignState.Published);Log(r,"انتشار آزمون الکترونیک");
        }
        else throw LmsError.Conflict("این عملیات در وضعیت فعلی امکان‌پذیر نیست.");
        r.Revision=Guid.NewGuid();return await data.Finish(tx,Row(r,o),exam,ct);
    });
}
