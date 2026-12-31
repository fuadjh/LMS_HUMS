using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class LmsExamDesign
{
    public async Task<ExamDesignArchivePage> Archive(int page,string? search,CancellationToken ct)
    {
        await access.AsTeacher(LmsPermissions.Teach,ct);
        if(!Enabled)return new(false,[],1,false);
        var term=ExamDesignRules.Optional(search,80);
        var self=access.ActorId;
        page=Math.Clamp(page,1,int.MaxValue/PageSize);
        var list=await (from r in data.Read<ExamDesignDraft>()
                        join o in data.Read<Offering>() on r.OfferingId equals o.Id
                        join c in data.Read<CatalogCourse>() on o.CourseId equals c.Id
                        join t in data.Read<Term>() on o.TermId equals t.Id
                        where r.OwnerId==self && o.LeadId==self && (term==null || r.Title.Contains(term) || c.Title.Contains(term) || c.Code.Contains(term) || o.GroupCode.Contains(term))
                        orderby r.CreatedUtc descending,r.Id descending
                        select new {r,c.Title,c.Code,o.GroupCode,t.Year,t.Season})
                        .Skip((page-1)*PageSize).Take(PageSize+1).ToArrayAsync(ct);
        var rows=list.Take(PageSize).Select(x=>
        {
            ct.ThrowIfCancellationRequested();
            var r=x.r;
            var row=new ExamDesignRow(r.Id,r.OfferingId,x.Title,x.GroupCode,LmsError.Season(x.Season)+" "+x.Year,r.Title,
                r.CreatedUtc,r.StartsUtc,(ExamDesignMode)r.Mode,(ExamDesignState)r.State,(ExamDesignHeld)r.Held,r.Count);
            var journal=History(r);
            return new ExamDesignArchiveRow(row,x.Code,Body(r).ArchiveNote,journal.QuestionRevisions?.LastOrDefault()?.AtUtc,journal.QuestionIssue);
        }).ToArray();
        return new(true,rows,page,list.Length>PageSize);
    }

    public Task<ExamDesignDetail> ReviseQuestion(Guid offering,Guid exam,Guid question,ExamDesignReviseQuestion input,CancellationToken ct)=>Write(async()=>
    {
        await using var tx=await data.Transaction(ct);
        var o=await Teacher(offering,true,ct);
        var row=await OwnExam(offering,exam,true,ct);
        Rev(row.Revision,input.ExpectedRevision);
        if(!CanRevise(row))throw LmsError.Conflict("این نسخه قابل ویرایش نیست؛ فقط پیش‌نویس یا پروندهٔ برگشتی ویرایش می‌شود.");
        var form=Body(row,true);
        var item=form.Items.SingleOrDefault(x=>x.Id==question)??throw LmsError.Missing();
        var prior=Clone(item);
        item.Title=input.Title;
        item.Stem=input.Stem;
        item.Options=input.Options;
        item.Key=input.Key;
        var note=LmsError.Text(input.Note,300);
        ExamDesignRules.Validate(form);
        item.BankOrigin = AfterContentEdit(item.BankOrigin,QuestionContent(prior),item);
        if(SameAuthoredQuestion(prior,item))throw LmsError.Invalid("متن، عنوان یا گزینه‌ها تغییری نکرده‌اند.");
        // The edited draft must not mutate a bank item or be mistaken for its former bank version.
        item.BankId=null;item.BankCluster=null;item.ClusterSize=null;
        row.Revision=Guid.NewGuid();
        Protect(row,form);
        Log(row,"بازنگری سؤال",j=>AppendQuestionHistory(j,[new(question,data.Now,note)]));
        return await data.Finish(tx,Detail(row,o),exam,ct);
    });

    private void SaveDraft(ExamDesignDraft row,ExamDesignForm form,ExamDesignForm? before)
    {
        var revisions=new List<ExamDesignQuestionRevision>();
        if(before is not null)
        {
            var time=data.Now;
            var old=before.Items.ToDictionary(q=>q.Id);
            foreach(var q in form.Items)
            {
                if(!old.Remove(q.Id,out var previous))revisions.Add(new(q.Id,time,"افزودن به طرح آزمون"));
                else if(!SameAuthoredQuestion(previous,q))revisions.Add(new(q.Id,time,"ویرایش در طراحی آزمون"));
            }
            foreach(var id in old.Keys)revisions.Add(new(id,time,"حذف از طرح آزمون"));
        }
        row.Title=form.Title;row.StartsUtc=form.StartsUtc;row.LastStartUtc=form.LastStartUtc;
        row.Count=form.Items.Length;row.Revision=Guid.NewGuid();
        Protect(row,form);
        Log(row,before is null?"ثبت طرح":"ثبت نسخهٔ طرح",j=>AppendQuestionHistory(j,revisions));
    }

    private static Journal AppendQuestionHistory(Journal j,IEnumerable<ExamDesignQuestionRevision> added)=>
        j with { QuestionRevisions=(j.QuestionRevisions??[]).Concat(added).TakeLast(400).ToArray() };

    private static bool SameAuthoredQuestion(ExamDesignQuestion a,ExamDesignQuestion b)
    {
        static ExamDesignQuestion Authored(ExamDesignQuestion item)
        {
            var q=Clone(item);
            q.BankId=null;q.BankCluster=null;q.ClusterSize=null;
            return q;
        }
        return JsonSerializer.Serialize(Authored(a),ExamDesignRules.Json)==JsonSerializer.Serialize(Authored(b),ExamDesignRules.Json);
    }
}
