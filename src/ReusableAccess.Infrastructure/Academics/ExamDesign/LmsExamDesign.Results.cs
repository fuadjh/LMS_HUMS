using Microsoft.EntityFrameworkCore;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure.Identity;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class LmsExamDesign
{
    private static void DemandResultCycle(ExamDesignDraft exam)
    {
        if (exam.Mode != N(ExamDesignMode.Electronic) || exam.State != N(ExamDesignState.Published) || exam.ResultsCloseUtc is null)
            throw LmsError.Missing();
    }

    private async Task<(ExamDesignDraft Exam, ExamDesignAttempt Attempt)> OwnResult(Guid offering, Guid exam, bool tracking, CancellationToken ct)
    {
        await Student(offering, ct);
        var now = data.Now;
        var r = await data.Read<ExamDesignDraft>().SingleOrDefaultAsync(x => x.Id == exam && x.OfferingId == offering &&
            x.ResultsPublishedUtc <= now, ct) ?? throw LmsError.Missing();
        DemandResultCycle(r);
        var attempts = tracking ? data.Db.Set<ExamDesignAttempt>() : data.Read<ExamDesignAttempt>();
        var row = await attempts.SingleOrDefaultAsync(x => x.ExamId == exam && x.StudentId == access.ActorId && x.ResultScore != null, ct)
            ?? throw LmsError.Missing();
        return (r, row);
    }

    private AttemptData ReadAnswers(ExamDesignDraft exam, ExamDesignAttempt attempt) =>
        crypto.Open<AttemptData>("attempt", exam.Id, exam.OfferingId, attempt.StudentId, attempt.Response);

    private ExamDesignResult ResultView(ExamDesignDraft exam, ExamDesignAttempt attempt)
    {
        var f = Body(exam);
        var choices = ReadAnswers(exam, attempt).Choices;
        var published = exam.ResultsPublishedUtc!.Value;
        return new(attempt.ResultScore!.Value, f.ScoreScale ?? 20m, published, published.AddHours(72),
            f.Items.Select((q, i) => new ExamDesignResultChoice(i + 1, q.Stem, q.Options, choices[i])).ToArray(),
            attempt.AppealText, attempt.AppealedUtc, attempt.AppealReply, attempt.AppealAnsweredUtc);
    }

    public async Task<ExamDesignResult> Result(Guid offering, Guid exam, CancellationToken ct)
    {
        var (r, a) = await OwnResult(offering, exam, false, ct);
        return ResultView(r, a);
    }

    public Task<ExamDesignResult> Appeal(Guid offering, Guid exam, ExamDesignAppealInput input, CancellationToken ct) => Write(async () =>
    {
        await using var tx = await data.Transaction(ct);
        var (r, a) = await OwnResult(offering, exam, true, ct);
        var now = data.Now;
        if (!ExamDesignRules.AppealOpen(r.ResultsPublishedUtc!.Value, now)) throw LmsError.Conflict("مهلت ۷۲ ساعتهٔ اعتراض پایان یافته است.");
        if (a.AppealedUtc.HasValue) throw LmsError.Conflict("برای این آزمون قبلاً اعتراض ثبت شده است.");
        a.AppealText = LmsError.Text(input.Text, 1500);
        a.AppealedUtc = now;
        a.Revision = Guid.NewGuid();
        return await data.Finish(tx, ResultView(r, a), exam, ct);
    });

    public async Task<ExamDesignReleaseStatus> ReleaseStatus(Guid offering, Guid exam, CancellationToken ct)
    {
        await Teacher(offering, false, ct);
        var r = await OwnExam(offering, exam, false, ct);
        DemandResultCycle(r);
        // Preserve result status without querying identifiable appeals for teachers who cannot release results.
        if (!access.HasTeacher(LmsPermissions.Release))
            return new(r.ResultsCloseUtc!.Value, r.ResultsPublishedUtc, r.AutoPublishResults, false, false, []);

        var appeals = await (from a in data.Read<ExamDesignAttempt>()
                             join u in data.Read<ApplicationUser>() on a.StudentId equals u.Id
                             where a.ExamId == exam && a.AppealedUtc != null
                             orderby a.AppealAnsweredUtc.HasValue, a.AppealedUtc descending, a.StudentId
                             select new ExamDesignAppealRow(a.StudentId, u.DisplayName, a.AppealText!, a.AppealedUtc!.Value,
                                 a.AppealReply, a.AppealAnsweredUtc)).Take(200).ToArrayAsync(ct);
        return new(r.ResultsCloseUtc!.Value, r.ResultsPublishedUtc, r.AutoPublishResults,
            !r.ResultsPublishedUtc.HasValue && r.ResultsCloseUtc <= data.Now, true, appeals)
        {
            CanSetAutomatic = !r.ResultsPublishedUtc.HasValue
        };
    }

    public Task<bool> SetResultMode(Guid offering, Guid exam, ExamDesignResultModeInput input, CancellationToken ct) => Write(async () =>
    {
        await Teacher(offering, false, ct);
        await access.AsTeacher(LmsPermissions.Release, ct);
        await using var tx = await data.Transaction(ct);
        var r = await OwnExam(offering, exam, true, ct);
        DemandResultCycle(r);
        if (r.ResultsPublishedUtc.HasValue) throw LmsError.Conflict("نتیجه منتشر شده و شیوهٔ انتشار دیگر قابل تغییر نیست.");
        if (input.Automatic is not bool automatic) throw LmsError.Invalid("شیوهٔ انتشار نتیجه را مشخص کنید.");
        if (r.AutoPublishResults != automatic)
        {
            r.AutoPublishResults = automatic;
            r.Revision = Guid.NewGuid();
        }
        return await data.Finish(tx, true, exam, ct);
    });

    public Task<bool> PublishResults(Guid offering, Guid exam, CancellationToken ct) => Write(async () =>
    {
        await Teacher(offering, false, ct);
        await access.AsTeacher(LmsPermissions.Release, ct);
        await using var tx = await data.Transaction(ct);
        var r = await OwnExam(offering, exam, true, ct);
        DemandResultCycle(r);
        if (r.ResultsPublishedUtc.HasValue) return true;
        if (r.ResultsCloseUtc > data.Now) throw LmsError.Conflict("مهلت شرکت در آزمون هنوز تمام نشده است.");
        await GradeAndRelease(r, data.Now, ct);
        return await data.Finish(tx, true, exam, ct);
    });

    public Task<bool> ReplyToAppeal(Guid offering, Guid exam, Guid student, ExamDesignAppealInput input, CancellationToken ct) => Write(async () =>
    {
        await Teacher(offering, false, ct);
        await access.AsTeacher(LmsPermissions.Release, ct);
        await using var tx = await data.Transaction(ct);
        var r = await OwnExam(offering, exam, false, ct);
        DemandResultCycle(r);
        if (!r.ResultsPublishedUtc.HasValue) throw LmsError.Missing();
        var a = await data.Db.Set<ExamDesignAttempt>().SingleOrDefaultAsync(x => x.ExamId == exam && x.StudentId == student && x.AppealedUtc != null, ct)
            ?? throw LmsError.Missing();
        if (a.AppealAnsweredUtc.HasValue) throw LmsError.Conflict("پاسخ این اعتراض قبلاً ثبت شده است.");
        a.AppealReply = LmsError.Text(input.Text, 1500);
        a.AppealAnsweredUtc = data.Now;
        a.Revision = Guid.NewGuid();
        return await data.Finish(tx, true, exam, ct);
    });

    internal Task<bool> AutoRelease(Guid exam, CancellationToken ct) => Write(async () =>
    {
        if (!Enabled) return false;
        await using var tx = await data.Transaction(ct);
        var now = data.Now;
        var r = await data.Db.Set<ExamDesignDraft>().SingleOrDefaultAsync(x => x.Id == exam && x.AutoPublishResults &&
            x.Mode == N(ExamDesignMode.Electronic) && x.State == N(ExamDesignState.Published) &&
            x.ResultsPublishedUtc == null && x.ResultsCloseUtc <= now, ct);
        if (r is null) return false;
        await GradeAndRelease(r, now, ct);
        return await data.Finish(tx, true, exam, ct);
    });

    private async Task GradeAndRelease(ExamDesignDraft r, DateTimeOffset now, CancellationToken ct)
    {
        var f = Body(r);
        var keys = ExamKeys(r);
        var attempts = await data.Db.Set<ExamDesignAttempt>().Where(a => a.ExamId == r.Id).ToArrayAsync(ct);
        foreach (var a in attempts)
        {
            ct.ThrowIfCancellationRequested();
            if (!Done(a, now)) throw LmsError.Conflict("یک تلاش هنوز باز است؛ بعداً دوباره بررسی کنید.");
            a.ResultScore = ExamDesignRules.ResultScore(f, keys, ReadAnswers(r, a).Choices);
            a.Revision = Guid.NewGuid();
        }
        r.ResultsPublishedUtc = data.Now;
        r.Revision = Guid.NewGuid();
    }
}
