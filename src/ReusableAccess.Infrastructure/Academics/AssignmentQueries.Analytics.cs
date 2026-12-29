using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class AssignmentQueries
{
    public async Task<ExamItemAnalysisReport> AnalyzeQuizAsync(Guid offeringId, Guid assessmentId, CancellationToken ct)
    {
        var now = data.Now;
        var w = await Authorize(offeringId, "teacher", now, ct);
        // Unlike grading, the analysis report is restricted to the offering's lead.
        if (!w.Lead) throw LmsError.Denied();
        await access.AsTeacher(LmsPermissions.Release, ct);
        var quiz = await Rows(w).SingleOrDefaultAsync(a => a.Id == assessmentId && a.QuizSpec != null, ct)
            ?? throw LmsError.Missing();
        if (quiz.PublishedUtc is not { } published || published > now ||
            AssignmentPolicies.Deadline(quiz) is not { } deadline || now < deadline || !AssignmentPolicies.Configured(quiz, w.Info.Term))
            throw LmsError.Conflict("تحلیل این آزمون پس از انتشار و پایان مهلت پاسخ‌گویی در دسترس است.");

        try
        {
            var questions = AssessmentQuiz.Read(quiz, true)!;
            var items = questions.Select(q => new ExamItemDefinition(q.Choices.Length, (q.CorrectIndex ?? -1) + 1)).ToArray();
            var grades = data.Read<AssessmentGrade>();
            var responseRows = from s in data.Read<Submission>()
                               join e in data.Read<Enrollment>() on s.EnrollmentId equals e.Id
                               join st in data.Read<StudyRecord>() on e.StudyRecordId equals st.Id
                               where s.AssessmentId == quiz.Id && e.OfferingId == offeringId && s.SentUtc < deadline &&
                                     grades.Any(g => g.SubmissionId == s.Id && g.Published && g.CreatedUtc <= now)
                               orderby st.StudentId, s.SentUtc descending, s.Attempt descending, s.Id descending
                               select new { st.StudentId, s.QuizAnswers };
            var answers = new List<int?[]>();
            Guid? prior = null;
            await foreach (var response in responseRows.AsAsyncEnumerable().WithCancellation(ct))
            {
                if (prior == response.StudentId) continue;
                prior = response.StudentId;
                if (answers.Count == ExamItemAnalyzer.MaxParticipants)
                    throw LmsError.Conflict("تعداد شرکت‌کنندگان از ظرفیت گزارش زنده بیشتر است.");
                var raw = JsonSerializer.Deserialize<int[]>(response.QuizAnswers ?? "null");
                if (raw is null || raw.Length != items.Length || raw.Where((choice, i) => choice < 0 || choice >= items[i].ChoiceCount).Any())
                    throw LmsError.Conflict("ساختار پاسخ‌های ثبت‌شده برای تحلیل معتبر نیست.");
                answers.Add(raw.Select(choice => (int?)(choice + 1)).ToArray());
            }
            return ExamItemAnalyzer.Analyze(items, answers, ct);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            throw LmsError.Conflict("ساختار سؤال یا پاسخ‌های ثبت‌شده برای تحلیل معتبر نیست.");
        }
    }
}
