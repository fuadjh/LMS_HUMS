using Microsoft.EntityFrameworkCore;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class LmsExamDesign
{
    public async Task<ExamItemAnalysisReport> AnalyzeResults(Guid offering, Guid exam, CancellationToken ct)
    {
        await Teacher(offering, false, ct);
        await access.AsTeacher(LmsPermissions.Release, ct);
        var row = await OwnExam(offering, exam, false, ct);
        DemandResultCycle(row);
        if (row.ResultsPublishedUtc is not { } published || published > data.Now)
            throw LmsError.Conflict("تحلیل پس از انتشار نتیجه در دسترس است.");

        var form = Body(row);
        var keys = ExamKeys(row);
        if (keys.Length != form.Items.Length || form.Items.Any(q => q.Options.Any(string.IsNullOrWhiteSpace)))
            throw LmsError.Conflict("ساختار سؤال‌های ثبت‌شده برای تحلیل معتبر نیست.");
        var items = form.Items.Select((q, i) => new ExamItemDefinition(q.Options.Length, keys[i], q.Weight ?? 1m, q.Penalty ?? 0m)).ToArray();
        var answers = new List<int?[]>();
        var attempts = data.Read<ExamDesignAttempt>().Where(a => a.ExamId == row.Id && a.ResultScore != null &&
                (a.SubmittedUtc <= published || a.DeadlineUtc <= published))
            .Take(ExamItemAnalyzer.MaxParticipants + 1)
            .Select(a => new { a.StudentId, a.Response });
        await foreach (var attempt in attempts.AsAsyncEnumerable().WithCancellation(ct))
        {
            if (answers.Count == ExamItemAnalyzer.MaxParticipants)
                throw LmsError.Conflict("تعداد شرکت‌کنندگان از ظرفیت گزارش زنده بیشتر است.");
            var choices = ReadAnswers(row, new ExamDesignAttempt { StudentId = attempt.StudentId, Response = attempt.Response }).Choices;
            if (choices is null) throw LmsError.Conflict("ساختار پاسخ‌های ثبت‌شده برای تحلیل معتبر نیست.");
            answers.Add(choices);
        }
        try { return ExamItemAnalyzer.Analyze(items, answers, ct); }
        catch (ArgumentException) { throw LmsError.Conflict("ساختار سؤال یا پاسخ‌های ثبت‌شده برای تحلیل معتبر نیست."); }
    }
}
