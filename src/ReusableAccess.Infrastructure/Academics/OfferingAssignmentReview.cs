using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Domain.Identity;
using ReusableAccess.Infrastructure.Identity;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class OfferingAssignmentReview(LmsData data, LmsAccess access, LmsGrading grading, ExamDesignProtection protection, IConfiguration config) : IOfferingAssignmentReview
{
    public async Task<LmsTableSlice<StudentEvaluationRow>> EvaluateAsync(Guid offeringId, LmsTablePage page, string? search, CancellationToken ct)
    {
        await Authorize(offeringId, ct);
        var term = LmsError.Text(search, 100, optional: true);
        var roster = from e in data.Read<Enrollment>()
                     join study in data.Read<StudyRecord>() on e.StudyRecordId equals study.Id
                     join user in data.Read<ApplicationUser>() on study.StudentId equals user.Id
                     where e.OfferingId == offeringId && e.Status == EnrollmentStatus.Active
                     select new { e.Id, StudentId = user.Id, Name = user.DisplayName, study.Number };
        if (term.Length != 0)
        {
            var number = string.Concat(term.Select(x => x switch
            {
                >= '۰' and <= '۹' => (char)('0' + x - '۰'),
                >= '٠' and <= '٩' => (char)('0' + x - '٠'),
                _ => x
            }));
            roster = roster.Where(x => x.Name.Contains(term) || x.Number.Contains(term) || x.Number.Contains(number));
        }
        var (actual, size, total) = await AcademicPaging.Bounds(roster, page, ct);
        var students = await roster.OrderBy(x => x.Name).ThenBy(x => x.Id)
            .Skip((actual - 1) * size).Take(size).ToArrayAsync(ct);
        if (students.Length == 0) return new([], total, actual, size);
        var ids = students.Select(x => x.Id).ToArray();
        var now = data.Now;
        var assessments = data.Read<Assessment>().Where(a => a.OfferingId == offeringId && a.Active &&
            a.QuizSpec == null && a.PublishedUtc != null && a.PublishedUtc <= now &&
            (a.OpensUtc == null || a.OpensUtc <= now));
        var tasks = await assessments.OrderBy(a => a.Title).ThenBy(a => a.Id).Select(a => new { a.Id, a.Title }).ToArrayAsync(ct);
        var attempts = await (from s in data.Read<Submission>()
                              join a in assessments on s.AssessmentId equals a.Id
                              where ids.Contains(s.EnrollmentId)
                              select new { s.EnrollmentId, s.AssessmentId, s.Attempt, s.Id,
                                  Limit = s.ScoreLimit ?? a.MaxScore,
                                  Score = data.Read<AssessmentGrade>().Where(g => g.SubmissionId == s.Id && g.Published)
                                      .OrderByDescending(g => g.Revision).Select(g => (decimal?)g.Score).FirstOrDefault() })
            .ToArrayAsync(ct);
        var byTask = attempts.ToLookup(x => (x.EnrollmentId, x.AssessmentId));
        var lessons = from l in data.Read<Lesson>()
                      join c in data.Read<Chapter>() on l.ChapterId equals c.Id
                      where c.OfferingId == offeringId && c.Active && !c.Retired && l.Active &&
                            c.PublishedUtc != null && c.PublishedUtc <= now &&
                            (c.VisibleFromUtc == null || c.VisibleFromUtc <= now) &&
                            (l.VisibleFromUtc == null || l.VisibleFromUtc <= now)
                      select l.StableLessonId ?? l.Id;
        lessons = lessons.Distinct();
        var lessonCount = await lessons.CountAsync(ct);
        var progress = await data.Read<LessonProgress>().Where(p => ids.Contains(p.EnrollmentId) &&
            p.ClearedUtc == null && lessons.Contains(p.LessonId)).Select(p => new { p.EnrollmentId, p.LessonId })
            .Distinct().ToArrayAsync(ct);
        var byStudent = progress.ToLookup(p => p.EnrollmentId);
        var examScores = new Dictionary<Guid, (decimal Mean, EvaluationExam[] Exams)>();
        if (config.GetValue<bool>("ExamDesign:Enabled"))
        {
            var studentIds = students.Select(x => x.StudentId).Distinct().ToArray();
            var released = data.Read<ExamDesignDraft>().Where(e => e.OfferingId == offeringId && e.ResultsPublishedUtc <= now &&
                e.Mode == (int)ExamDesignMode.Electronic && e.State == (int)ExamDesignState.Published);
            var scores = await (from a in data.Read<ExamDesignAttempt>()
                                join e in released on a.ExamId equals e.Id
                                where studentIds.Contains(a.StudentId) && a.ResultScore != null
                                select new { a.StudentId, a.ExamId, Score = a.ResultScore!.Value }).ToArrayAsync(ct);
            var examIds = scores.Select(x => x.ExamId).Distinct().ToArray();
            if (examIds.Length > 0)
            {
                var exams = await released.Where(e => examIds.Contains(e.Id)).Select(e => new { e.Id, e.OwnerId, e.Body, e.Title }).ToArrayAsync(ct);
                var papers = exams.ToDictionary(e => e.Id, e => (e.Title,
                    Scale: protection.Open<ExamDesignForm>("draft", e.Id, offeringId, e.OwnerId, e.Body).ScoreScale ?? 20m));
                examScores = scores.GroupBy(x => x.StudentId).ToDictionary(g => g.Key, g =>
                {
                    var detail = g.Select(x => new EvaluationExam(papers[x.ExamId].Title, x.Score, papers[x.ExamId].Scale))
                        .OrderBy(x => x.Title, StringComparer.Ordinal).ThenBy(x => x.Score).ThenBy(x => x.Scale).ToArray();
                    return (Math.Round(detail.Average(x => 20m * x.Score / x.Scale), 2, MidpointRounding.AwayFromZero), detail);
                });
            }
        }
        var result = students.Select(s =>
        {
            var hasExams = examScores.TryGetValue(s.StudentId, out var published);
            return new StudentEvaluationRow(s.Name, s.Number,
            lessonCount == 0 ? null : 20m * byStudent[s.Id].Count() / lessonCount,
            tasks.Select(a =>
            {
                var group = byTask[(s.Id, a.Id)];
                var attempt = group.Where(x => x.Score != null && x.Limit > 0).OrderByDescending(x => x.Attempt)
                    .ThenByDescending(x => x.Id).FirstOrDefault();
                return new EvaluationTask(a.Title, attempt?.Score is decimal score && attempt.Limit > 0
                    ? Math.Clamp(score * 20m / attempt.Limit, 0m, 20m) : null, group.Any());
            }).ToArray())
            {
                PublishedExamOutOfTwenty = hasExams ? published.Mean : null,
                PublishedExams = published.Exams ?? []
            };
        }).ToArray();
        return new(result, total, actual, size);
    }

    private const int HistorySize = 20;

    private sealed class WorkRow
    {
        public Submission Submission { get; init; } = null!;
        public Assessment Assessment { get; init; } = null!;
        public Enrollment Enrollment { get; init; } = null!;
        public string Student { get; init; } = "";
        public string StudentNumber { get; init; } = "";
    }

    private async Task<OfferingInfo> Authorize(Guid offeringId, CancellationToken ct)
    {
        await access.AsTeacher(LmsPermissions.Teach, ct);
        if (!access.HasTeacher(LmsPermissions.Grade) && !access.HasTeacher(LmsPermissions.Release)) throw LmsError.Denied();
        var info = await access.Offering(offeringId, ct);
        await grading.GradeRead(info, ct); // Requires the lead or an active co-teacher with explicit grading authority.
        return info;
    }

    // Scope both sides of the work to this particular offering, not just the assessment id or a global page.
    private IQueryable<WorkRow> Work(Guid offeringId) =>
        from a in data.Read<Assessment>()
        join s in data.Read<Submission>() on a.Id equals s.AssessmentId
        join e in data.Read<Enrollment>() on s.EnrollmentId equals e.Id
        join study in data.Read<StudyRecord>() on e.StudyRecordId equals study.Id
        join user in data.Read<ApplicationUser>() on study.StudentId equals user.Id
        where a.OfferingId == offeringId && e.OfferingId == offeringId && a.QuizSpec == null
        select new WorkRow { Submission = s, Assessment = a, Enrollment = e, Student = user.DisplayName, StudentNumber = study.Number };

    public async Task<LmsTableSlice<AssignmentReviewRow>> ListAsync(Guid offeringId, bool pending, string? search,
        LmsTablePage page, CancellationToken ct)
    {
        await Authorize(offeringId, ct);
        var query = Work(offeringId);
        var grades = data.Read<AssessmentGrade>();
        if (pending)
            query = query.Where(x => x.Enrollment.Status == EnrollmentStatus.Active && x.Assessment.Active &&
                x.Assessment.PublishedUtc != null && !grades.Any(g => g.SubmissionId == x.Submission.Id && g.Published));
        var text = LmsError.Text(search, 80, true);
        if (text.Length != 0)
        {
            var number = IdentityRules.NormalizeDigits(text);
            query = query.Where(x => x.Student.Contains(text) || x.StudentNumber.Contains(text) ||
                x.StudentNumber.Contains(number) || x.Assessment.Title.Contains(text));
        }

        var (actual, size, total) = await AcademicPaging.Bounds(query, page, ct);
        // Return only row metadata. The response body, files and private feedback are fetched per attempt.
        var rows = await query.OrderBy(x => x.Submission.SentUtc).ThenBy(x => x.Submission.Id)
            .Skip((actual - 1) * size).Take(size)
            .Select(x => new AssignmentReviewRow(x.Submission.Id, x.Assessment.Title, x.Student, x.StudentNumber,
                x.Submission.Attempt, x.Submission.SentUtc, x.Submission.IsLate, x.Enrollment.Status,
                grades.Any(g => g.SubmissionId == x.Submission.Id), grades.Any(g => g.SubmissionId == x.Submission.Id && g.Published)))
            .ToArrayAsync(ct);
        return new(rows, total, actual, size);
    }

    private async Task<WorkRow> Find(Guid offeringId, Guid submissionId, CancellationToken ct)
        => await Work(offeringId).SingleOrDefaultAsync(x => x.Submission.Id == submissionId, ct) ?? throw LmsError.Missing();

    private static decimal AttemptLimit(WorkRow row) => row.Submission.ScoreLimit ?? row.Assessment.MaxScore;
    private static decimal ReviewLimit(WorkRow row) => Math.Min(20m, AttemptLimit(row));
    private static bool PublishedAssignment(WorkRow row) => row.Assessment.Active && row.Assessment.PublishedUtc is not null;

    public async Task<AssignmentReviewDetail> DetailAsync(Guid offeringId, Guid submissionId, CancellationToken ct)
    {
        var info = await Authorize(offeringId, ct);
        var row = await Find(offeringId, submissionId, ct);
        var a = row.Assessment;
        var s = row.Submission;
        var showStudentVoice = data.Now < info.Term.EndsUtc;
        var files = await (from f in data.Read<SubmissionFile>() join m in data.Read<Media>() on f.MediaId equals m.Id
                           where f.SubmissionId == s.Id && (m.Purpose == MediaPurpose.Submission ||
                                m.Purpose == MediaPurpose.StudentAssignmentVoice && showStudentVoice)
                           orderby m.Name, f.Id select new FileRow(m.Id, m.Name, m.Bytes, m.Extension)
                               { IsVoice = m.Purpose == MediaPurpose.StudentAssignmentVoice }).ToArrayAsync(ct);
        var history = await data.Read<AssessmentGrade>().Where(g => g.SubmissionId == s.Id)
            .OrderByDescending(g => g.Revision).Take(HistorySize + 1).ToArrayAsync(ct);
        var attempt = new AttemptRow(s.Id, s.EnrollmentId, row.Student, s.Attempt, s.SentUtc, s.IsLate, s.Body,
            files, history.Take(HistorySize).Select(g => LmsGrading.Row(g)).ToArray(), s.ScoreLimit);
        var writable = info.Offering.Active && !AcademicRules.IsClosed(info.Term, data.Now) &&
            row.Enrollment.Status == EnrollmentStatus.Active && PublishedAssignment(row);
        return new(a.Id, a.Title, row.StudentNumber, row.Enrollment.Status, a.Prompt, a.Rubric, attempt,
            a.MaxScore, AttemptLimit(row), ReviewLimit(row), writable && access.HasTeacher(LmsPermissions.Grade),
            writable && access.HasTeacher(LmsPermissions.Release), history.Length > HistorySize);
    }

    public async Task<Guid> GradeAsync(Guid offeringId, Guid submissionId, AssignmentReviewGradeInput input, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        var info = await Authorize(offeringId, ct);
        if (!access.HasTeacher(input.Publish ? LmsPermissions.Release : LmsPermissions.Grade)) throw LmsError.Denied();
        var row = await Find(offeringId, submissionId, ct);
        if (!PublishedAssignment(row)) throw LmsError.Conflict("از صف فقط می‌توان نمرهٔ تکلیف فعال و منتشرشده را ثبت کرد.");
        if (input.Score is not { } score) throw LmsError.Invalid("نمره را وارد کنید.");
        if (input.ExpectedRevision is not { } revision || revision < 0)
            throw LmsError.Invalid("ابتدا جزئیات پاسخ را دوباره باز کنید.");
        return await grading.RecordAttemptGrade(tx, row.Submission, info, row.Enrollment, new GradeEdit(score, input.Feedback, input.Publish) { VoiceId = input.VoiceId },
            ReviewLimit(row), ct, revision);
    }
}
