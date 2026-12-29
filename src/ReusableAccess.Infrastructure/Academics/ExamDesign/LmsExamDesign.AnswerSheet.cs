using Microsoft.EntityFrameworkCore;
using ReusableAccess.Contracts;
using ReusableAccess.Application.Academics;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class LmsExamDesign : IExamAnswerSheetSettings
{
    // Kept in the existing protected exam journal; older journals lack this field.
    private sealed record AnswerSheetPolicy(int Hours = 72, bool ShowFullStem = false, bool ShowKey = false,
        DateTimeOffset? ExtendedUntilUtc = null);

    private AnswerSheetPolicy SheetPolicy(ExamDesignDraft row) => History(row).AnswerSheet ?? new();
    private static DateTimeOffset? SheetExpiry(ExamDesignDraft row, AnswerSheetPolicy policy) =>
        policy.ExtendedUntilUtc ?? row.ResultsPublishedUtc?.AddHours(policy.Hours);

    private ExamAnswerSheetSettings AnswerSheetSettings(ExamDesignDraft row)
    {
        var policy = SheetPolicy(row);
        return new(row.Revision, policy.Hours, policy.ShowFullStem, policy.ShowKey, SheetExpiry(row, policy));
    }

    private static void DemandSheetHours(int hours)
    {
        if (hours is < 1 or > 720) throw LmsError.Invalid("مدت پاسخ‌برگ باید بین ۱ تا ۷۲۰ ساعت باشد.");
    }

    public Task<bool> SetAnswerSheetPolicy(Guid offering, Guid exam, ExamAnswerSheetPolicyInput input, CancellationToken ct) => Write(async () =>
    {
        await Teacher(offering, false, ct);
        await access.AsTeacher(LmsPermissions.Release, ct);
        DemandSheetHours(input.Hours);
        await using var tx = await data.Transaction(ct);
        var row = await OwnExam(offering, exam, true, ct);
        DemandResultCycle(row);
        if (row.ResultsPublishedUtc.HasValue) throw LmsError.Conflict("نتیجه منتشر شده است؛ فقط تمدید مهلت ممکن است.");
        Rev(row.Revision, input.ExpectedRevision);
        var policy = new AnswerSheetPolicy(input.Hours, input.ShowFullStem, input.ShowKey);
        Log(row, $"تنظیم پاسخ‌برگ: {input.Hours} ساعت؛ متن کامل: {input.ShowFullStem}؛ نمایش کلید: {input.ShowKey}", j => j with { AnswerSheet = policy });
        row.Revision = Guid.NewGuid();
        return await data.Finish(tx, true, exam, ct);
    });

    public Task<bool> ExtendAnswerSheet(Guid offering, Guid exam, ExamAnswerSheetExtensionInput input, CancellationToken ct) => Write(async () =>
    {
        await Teacher(offering, false, ct);
        await access.AsTeacher(LmsPermissions.Release, ct);
        DemandSheetHours(input.Hours);
        await using var tx = await data.Transaction(ct);
        var row = await OwnExam(offering, exam, true, ct);
        DemandResultCycle(row);
        var policy = SheetPolicy(row);
        var now = data.Now;
        if (row.ResultsPublishedUtc is not { } published || published > now || SheetExpiry(row, policy) is not { } current)
            throw LmsError.Conflict("نتیجه هنوز منتشر نشده است.");
        Rev(row.Revision, input.ExpectedRevision);
        var until = (current > now ? current : now).AddHours(input.Hours);
        Log(row, $"تمدید پاسخ‌برگ تا {until:O}", j => j with { AnswerSheet = policy with { ExtendedUntilUtc = until } });
        row.Revision = Guid.NewGuid();
        return await data.Finish(tx, true, exam, ct);
    });

    private async Task<ExamDesignResult> ResultView(ExamDesignDraft exam, ExamDesignAttempt attempt, CancellationToken ct)
    {
        var published = exam.ResultsPublishedUtc!.Value;
        var policy = SheetPolicy(exam);
        var until = SheetExpiry(exam, policy);
        var score = attempt.ResultScore!.Value;
        var cohort = await data.Read<ExamDesignAttempt>().Where(a => a.ExamId == exam.Id && a.ResultScore != null)
            .GroupBy(a => a.ExamId)
            .Select(g => new { Count = g.Count(), Ahead = g.Count(a => a.ResultScore > score) }).SingleAsync(ct);
        var form = Body(exam);
        var now = data.Now;
        ExamDesignResultChoice[] answers = [];
        if (until is { } end && now < end)
        {
            var choices = ReadAnswers(exam, attempt).Choices;
            var keys = policy.ShowKey ? ExamKeys(exam) : null;
            answers = form.Items.Select((q, i) => new ExamDesignResultChoice(i + 1,
                policy.ShowFullStem ? q.Stem : ShortStem(q.Stem), [], choices[i])
            {
                ChoiceCount = q.Options.Length,
                CorrectOption = keys?[i]
            }).ToArray();
        }
        now = data.Now;
        if (until <= now) answers = [];
        return new(score, form.ScoreScale ?? 20m, published, published.AddHours(72), answers,
            attempt.AppealText, attempt.AppealedUtc, attempt.AppealReply, attempt.AppealAnsweredUtc)
        {
            Rank = cohort.Count >= 5 ? cohort.Ahead + 1 : null,
            RankedParticipants = cohort.Count >= 5 ? cohort.Count : null,
            AnswerSheetUntilUtc = until,
            ServerNowUtc = now,
            ShowFullStem = policy.ShowFullStem && answers.Length > 0
        };
    }

    private static string ShortStem(string stem)
    {
        var words = ExamDesignRules.Plain(stem).Split((char[]?)null, 5, StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" ", words.Take(4)) + (words.Length > 4 ? " …" : "");
    }
}
