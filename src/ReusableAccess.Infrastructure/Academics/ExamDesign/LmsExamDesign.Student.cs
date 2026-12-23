using Microsoft.EntityFrameworkCore;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class LmsExamDesign
{
    private sealed record AttemptData(int?[] Choices,long[] UsedTicks);
    private async Task<OfferingInfo> Student(Guid offering,CancellationToken ct)
    {
        DemandEnabled(); await access.AsStudent(LmsPermissions.Learn,ct);
        var o=await access.Offering(offering,ct);
        await access.ActiveEnrollment(offering,ct);
        if(!AcademicRules.CanReadOfferingActivities(data.Now,o.Offering,o.Term))throw LmsError.Denied();
        return o;
    }
    public async Task<ExamDesignStudentRow[]> StudentHome(Guid offering,CancellationToken ct)
    {
        if(!Enabled)return [];
        await Student(offering,ct);var who=access.ActorId;
        var rows=await data.Read<ExamDesignDraft>().Where(r=>r.OfferingId==offering && r.Mode==(int)ExamDesignMode.Electronic &&
            r.State==(int)ExamDesignState.Published && r.StartsUtc!=null && r.LastStartUtc!=null).OrderByDescending(x=>x.StartsUtc).Take(200)
            .Select(x=>new{x.Id,x.Title,x.StartsUtc,x.LastStartUtc}).ToArrayAsync(ct);
        var ids=rows.Select(x=>x.Id).ToArray();
        var done=(await data.Read<ExamDesignAttempt>().Where(x=>ids.Contains(x.ExamId) && x.StudentId==who)
            .Select(x=>new{x.ExamId,x.SubmittedUtc,x.DeadlineUtc}).ToArrayAsync(ct)).ToDictionary(x=>x.ExamId);
        var now=data.Now;
        return rows.Select(x=>new ExamDesignStudentRow(x.Id,x.Title,x.StartsUtc!.Value,x.LastStartUtc!.Value,done.ContainsKey(x.Id),
            done.TryGetValue(x.Id,out var a) && (a.SubmittedUtc.HasValue || a.DeadlineUtc<=now))
            {CanStart=!done.ContainsKey(x.Id) && x.StartsUtc<=now && now<x.LastStartUtc,ServerNowUtc=now}).ToArray();
    }
    public Task<ExamDesignAttemptView> Attempt(Guid offering,Guid exam,bool start,ExamDesignAttemptChange? change,CancellationToken ct)=>Write(async()=>
    {
        await using var tx=(start||change is not null)?await data.Transaction(ct):null;
        await Student(offering,ct);
        var r=await data.Read<ExamDesignDraft>().SingleOrDefaultAsync(x=>x.OfferingId==offering && x.Id==exam &&
            x.Mode==(int)ExamDesignMode.Electronic && x.State==(int)ExamDesignState.Published,ct)??throw LmsError.Missing();
        var form=Body(r);ExamDesignRules.Ready(form);
        var actor=access.ActorId;var now=data.Now;
        var source=tx is null?data.Read<ExamDesignAttempt>():data.Db.Set<ExamDesignAttempt>();
        var row=await source.SingleOrDefaultAsync(x=>x.StudentId==actor && x.ExamId==exam,ct);
        if(row is null)
        {
            if(r.ResultsPublishedUtc.HasValue || !start || now<form.StartsUtc || now>=form.LastStartUtc || (form.Timing==ExamDesignTiming.CommonEnd && now>=form.EndsUtc))
                throw LmsError.Conflict("اکنون امکان آغاز آزمون وجود ندارد یا تلاش قبلی یافت نشد.");
            row=new(){ExamId=exam,StudentId=actor,Revision=Guid.NewGuid(),DeadlineUtc=ExamDesignRules.Deadline(form,now),ActiveSinceUtc=now};
            row.Response=ProtectAttempt(row,r,new(new int?[r.Count],new long[r.Count]));data.Db.Add(row);
        }
        var answer=crypto.Open<AttemptData>("attempt",exam,offering,actor,row.Response);
        if(!r.ResultsPublishedUtc.HasValue && !Done(row,now) && change is not null)
        {
            Rev(row.Revision,change.ExpectedRevision);
            int index=row.Current;
            var q=form.Items[index];
            var cutoff=QuestionEnd(row,form,answer);
            if(change.Choice is int choice)
            {
                if(choice<1 || choice>q.Options.Length || string.IsNullOrWhiteSpace(q.Options[choice-1]))throw LmsError.Invalid("گزینه معتبر نیست.");
                if(cutoff.HasValue && cutoff<=now)throw LmsError.Conflict("زمان سؤال پایان یافته؛ به سؤال بعد بروید.");
                answer.Choices[index]=choice;
            }
            if(change.Action is "next" or "back")
            {
                int shift=change.Action=="next"?1:-1; int next=index+shift;
                if(next<0 || next>=form.Items.Length || shift<0 && !form.CanGoBack)throw LmsError.Invalid("بازگشت یا حرکت به این سؤال مجاز نیست.");
                answer.UsedTicks[index]+=Math.Max(0,(now-row.ActiveSinceUtc).Ticks);
                row.Current=next;row.ActiveSinceUtc=now;
            }
            else if(change.Action=="finish")row.SubmittedUtc=now;
            else if(change.Action!="select")throw LmsError.Invalid("اقدام نامعتبر است.");
            row.Response=ProtectAttempt(row,r,answer);row.Revision=Guid.NewGuid();
        }
        bool done=r.ResultsPublishedUtc.HasValue || Done(row,now); var current=form.Items[row.Current];string title=ExamDesignRules.Norm(current.ScenarioTitle);
        int total=0,ordinal=0;
        if(title!="")
        {
            total=form.Items.Count(q=>ExamDesignRules.Norm(q.ScenarioTitle)==title);
            ordinal=form.Items.Take(row.Current+1).Count(q=>ExamDesignRules.Norm(q.ScenarioTitle)==title);
        }
        var view=new ExamDesignAttemptView(row.Revision,row.DeadlineUtc,done?null:QuestionEnd(row,form,answer),done,form.Items.Length,
            form.CanGoBack,done?null:answer.Choices[row.Current],done?null:ExamDesignRules.Visible(current,row.Current+1),ordinal,total){ServerNowUtc=now, HasPublishedResult=done && r.ResultsPublishedUtc<=now && row.ResultScore.HasValue};
        data.Resource(exam);return tx is null?view:await data.Finish(tx,view,exam,ct);
    });
    private byte[] ProtectAttempt(ExamDesignAttempt a,ExamDesignDraft r,AttemptData d)=>crypto.Pack("attempt",r.Id,r.OfferingId,a.StudentId,d);
    private static bool Done(ExamDesignAttempt a,DateTimeOffset now)=>a.SubmittedUtc.HasValue || now>=a.DeadlineUtc;
    private static DateTimeOffset? QuestionEnd(ExamDesignAttempt a,ExamDesignForm f,AttemptData d)
    {
        var limit=f.Items[a.Current].Seconds??f.DefaultQuestionSeconds;
        if(!limit.HasValue)return null;
        var end=a.ActiveSinceUtc.AddTicks(Math.Max(0,TimeSpan.FromSeconds(limit.Value).Ticks-d.UsedTicks[a.Current]));
        return end<a.DeadlineUtc?end:a.DeadlineUtc;
    }
}
