using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class StudentDashboard(LmsData data, LmsAccess access, IConfiguration config) : IStudentDashboard
{
    private const int Size = 10;
    private const int LogoLimit = 128 * 1024;
    private sealed class Owned
    {
        public Enrollment Enrollment { get; init; } = null!;
        public Offering Offering { get; init; } = null!;
        public CatalogCourse Course { get; init; } = null!;
        public Term Term { get; init; } = null!;
    }
    private IQueryable<Term> Current(DateTimeOffset now) => data.Read<Term>()
        .Where(t => t.Active && t.ClosedUtc == null && t.StartsUtc <= now && now < t.EndsUtc);
    private IQueryable<Owned> Own(Guid study, DateTimeOffset now) =>
        from e in data.Read<Enrollment>()
        join o in data.Read<Offering>() on e.OfferingId equals o.Id
        join c in data.Read<CatalogCourse>() on o.CourseId equals c.Id
        join t in Current(now) on o.TermId equals t.Id
        where e.StudyRecordId == study && e.Status == EnrollmentStatus.Active && o.Active
        select new Owned { Enrollment = e, Offering = o, Course = c, Term = t };

    private IQueryable<Guid> ReadableDiscussionOfferings(Guid? studyId, DateTimeOffset now)
    {
        var actor = access.ActorId;
        var own = from e in data.Read<Enrollment>() join r in data.Read<StudyRecord>() on e.StudyRecordId equals r.Id
                  where r.StudentId == actor
                  select new { Enrollment = e, Current = r.EndedUtc == null };
        return from o in data.Read<Offering>() join t in data.Read<Term>() on o.TermId equals t.Id
               where o.Active && t.StartsUtc <= now &&
                   own.Where(x => x.Enrollment.OfferingId == o.Id)
                       .OrderByDescending(x => x.Current).ThenByDescending(x => x.Enrollment.CreatedUtc)
                       .Select(x => (bool?)(x.Enrollment.Status == EnrollmentStatus.Active &&
                            (x.Enrollment.StudyRecordId == studyId || !t.Active || t.ClosedUtc != null || t.EndsUtc <= now)))
                       .FirstOrDefault() == true
               select o.Id;
    }

    private IQueryable<StudentDashboardSeen> Seen(string kind)
    {
        var actor = access.ActorId;
        return data.Read<StudentDashboardSeen>().Where(r => r.UserId == actor && r.Kind == kind);
    }

    private IQueryable<Guid> CohortMessages(Guid cohort)
    {
        var actor = access.ActorId;
        return data.Read<CohortMessage>().Where(m => m.CohortId == cohort && m.SenderId != actor &&
            (m.RecipientId == null || m.RecipientId == actor)).Select(m => m.Id);
    }

    private IQueryable<Guid> DiscussionMessages(Guid? studyId, DateTimeOffset now)
    {
        var actor = access.ActorId;
        var rooms = ReadableDiscussionOfferings(studyId, now);
        return data.Read<CourseDiscussionMessage>().Where(m => m.SenderId != actor && (m.PrivateStudentId == null || m.PrivateStudentId == actor) && rooms.Contains(m.OfferingId)).Select(m => m.Id);
    }

    private UniversityBranding Brand(UniversityDashboardSettings? row) =>
        new(row?.Title ?? config["Lms:UniversityName"] ?? "دانشگاه علوم پزشکی", row?.LogoPng);

    private async Task<UniversityBranding> Branding(CancellationToken ct) =>
        Brand(await data.Read<UniversityDashboardSettings>().SingleOrDefaultAsync(x => x.Id == 1, ct));

    public async Task<UniversityBranding> PanelBranding(CancellationToken ct)
    {
        // The shared header exposes only the university name and logo to users with an LMS panel.
        var user = await access.Load(ct);
        if (!user.IsPlatformSuperAdmin && !access.EducationAdmin && !access.Teacher && !access.Student)
            throw LmsError.Denied();
        return await Branding(ct);
    }

    public async Task<UniversityBranding> AdminBranding(CancellationToken ct)
    {
        await access.AsPlatform(ct);
        return await Branding(ct);
    }

    public async Task<UniversityBranding> SaveBranding(UniversityBrandingEdit edit, CancellationToken ct)
    {
        await access.AsPlatform(ct);
        var title = LmsError.Text(edit.Title, 150);
        if (edit.LogoPng is { } bytes && (edit.RemoveLogo || bytes.Length > LogoLimit || !LearningImageEnvelope.ValidLogo(bytes)))
            throw LmsError.Invalid("لوگو باید PNG معتبر، حداکثر ۵۱۲ در ۵۱۲ پیکسل و ۱۲۸ کیلوبایت باشد.");
        await using var tx = await data.Transaction(ct);
        var row = await data.Db.Set<UniversityDashboardSettings>().SingleOrDefaultAsync(x => x.Id == 1, ct);
        if (row is null) { row = new() { Id = 1 }; data.Db.Add(row); }
        row.Title = title;
        if (edit.RemoveLogo) row.LogoPng = null;
        else if (edit.LogoPng is not null) row.LogoPng = edit.LogoPng;
        return await data.Finish(tx, Brand(row), null, ct);
    }

    public async Task<StudentDashboardData> Read(int page, CancellationToken ct)
    {
        await access.AsStudent(LmsPermissions.Learn, ct);
        var actor = await access.Load(ct);
        if (page < 1) throw LmsError.Invalid("شمارهٔ صفحه معتبر نیست.");
        var now = data.Now;
        var study = await access.ActiveStudy(ct);
        var terms = await Current(now).OrderBy(t => t.StartsUtc).ThenBy(t => t.Id).Select(t => new { t.Season, t.Year }).ToArrayAsync(ct);
        var titles = terms.Select(t => $"{LmsError.Season(t.Season)} {t.Year}").Distinct().ToArray();
        var brand = await Branding(ct);
        var studyLabel = study is null ? null : $"{study.Cohort.ProgramTitle} · ورودی {LmsError.Season(study.Cohort.EntrySeason)} {study.Cohort.EntryYear}";
        var active = study is { Cohort.Active: true } ? study : null;
        int? unread = null;
        if (access.HasStudent(LmsPermissions.Chat))
        {
            var readDiscussion = Seen("discussion");
            unread = await DiscussionMessages(active?.Record.Id, now).CountAsync(id => !readDiscussion.Any(r => r.ItemId == id), ct);
            if (active is not null)
            {
                var readChat = Seen("chat");
                unread += await CohortMessages(active.Cohort.Id).CountAsync(id => !readChat.Any(r => r.ItemId == id), ct);
            }
        }
        if (active is null)
            return new(brand, actor.DisplayName, studyLabel, titles, 0, 0, 0, unread, 1, Size, [], []);

        var studyId = active.Record.Id;
        var cohort = active.Cohort;
        var owned = Own(studyId, now);
        var total = await owned.CountAsync(ct);
        page = Math.Min(page, Math.Max(1, total / Size + (total % Size == 0 ? 0 : 1)));
        var pageRows = await owned.OrderByDescending(x => x.Term.StartsUtc).ThenBy(x => x.Course.Title).ThenBy(x => x.Offering.GroupCode)
            .ThenBy(x => x.Offering.Id).Skip((page - 1) * Size).Take(Size)
            .Select(x => new { x.Offering.Id, x.Course.Title, x.Offering.GroupCode, x.Offering.TitleCardColor,
                x.Term.Season, x.Term.Year, EnrollmentId = x.Enrollment.Id }).ToArrayAsync(ct);
        var cards = new List<StudentCourseCard>(Size);
        if (pageRows.Length != 0)
        {
            var ids = pageRows.Select(x => x.Id).ToArray();
            var enrollments = pageRows.Select(x => x.EnrollmentId).ToArray();
            var visible = await (from c in data.Read<Chapter>() join l in data.Read<Lesson>() on c.Id equals l.ChapterId
                where ids.Contains(c.OfferingId) && c.Active && !c.Retired && c.PendingBaseId == null && c.PublishedUtc != null &&
                      (c.VisibleFromUtc == null || c.VisibleFromUtc <= now) && (c.VisibleUntilUtc == null || now < c.VisibleUntilUtc) &&
                      l.Active && !l.NeedsAvailabilityReview && (l.VisibleFromUtc == null || l.VisibleFromUtc <= now) &&
                      (l.VisibleUntilUtc == null || now < l.VisibleUntilUtc)
                select new
                {
                    c.OfferingId, Key = l.StableLessonId ?? l.Id,
                    Materials = data.Read<LearningMaterial>().Count(m => m.LessonId == l.Id && !m.Removed) +
                        (from link in data.Read<LessonFile>() join media in data.Read<Media>() on link.MediaId equals media.Id
                         where link.LessonId == l.Id select link.Id).Count() + (l.Body == "" ? 0 : 1)
                }).ToArrayAsync(ct);
            var done = (await data.Read<LessonProgress>().Where(p => enrollments.Contains(p.EnrollmentId) && p.ClearedUtc == null)
                .Select(p => new { p.EnrollmentId, p.LessonId }).ToArrayAsync(ct)).Select(p => (p.EnrollmentId, p.LessonId)).ToHashSet();
            var grouped = visible.ToLookup(l => l.OfferingId);
            // Count readable, configured tasks (not hidden windows or unpublished drafts).
            var assessmentsOnPage = await (from a in data.Read<Assessment>()
                join o in data.Read<Offering>() on a.OfferingId equals o.Id
                join term in Current(now) on o.TermId equals term.Id
                where ids.Contains(o.Id) && a.Active && a.PublishedUtc != null &&
                      a.DueUtc != null && a.CutoffUtc != null && a.DueUtc >= term.StartsUtc && a.DueUtc <= term.EndsUtc &&
                      a.CutoffUtc >= a.DueUtc && a.CutoffUtc <= term.EndsUtc &&
                      (a.OpensUtc == null || a.OpensUtc >= term.StartsUtc && a.OpensUtc < a.DueUtc && a.OpensUtc <= now) &&
                      (a.VisibleUntilUtc == null || now < a.VisibleUntilUtc)
                group a by new { a.OfferingId, Quiz = a.QuizSpec != null } into g
                select new { g.Key, Total = g.Count() }).ToDictionaryAsync(g => (g.Key.OfferingId, g.Key.Quiz), g => g.Total, ct);
            var onlineOnPage = await data.Read<OnlineClass>().Where(x => ids.Contains(x.OfferingId) && !x.Cancelled)
                .GroupBy(x => x.OfferingId).Select(g => new { OfferingId = g.Key, Total = g.Count() })
                .ToDictionaryAsync(g => g.OfferingId, g => g.Total, ct);
            foreach (var x in pageRows)
            {
                var lessons = grouped[x.Id];
                cards.Add(new(x.Id, x.Title, x.GroupCode, $"{LmsError.Season(x.Season)} {x.Year}", x.TitleCardColor,
                    lessons.Count(l => done.Contains((x.EnrollmentId, l.Key))), lessons.Count())
                {
                    Materials = lessons.Sum(l => l.Materials),
                    Assignments = assessmentsOnPage.GetValueOrDefault((x.Id, false)),
                    Quizzes = assessmentsOnPage.GetValueOrDefault((x.Id, true)),
                    OnlineClasses = onlineOnPage.GetValueOrDefault(x.Id)
                });
            }
        }

        var cohortId = cohort.Id; var facultyId = cohort.FacultyId; var majorId = cohort.MajorId;
        var targets = data.Read<OfferingCohort>();
        var offered = await (from o in data.Read<Offering>() join t in Current(now) on o.TermId equals t.Id
            join c in data.Read<CatalogCourse>() on o.CourseId equals c.Id
            where o.Active && c.Active && t.EnrollOpensUtc <= now &&
                (o.Audience == OfferingAudience.General || o.Audience == OfferingAudience.Common && c.FacultyId == facultyId ||
                 o.Audience == OfferingAudience.Specialized && o.OwnerMajorId == majorId) &&
                (!targets.Any(x => x.OfferingId == o.Id) || targets.Any(x => x.OfferingId == o.Id && x.CohortId == cohortId))
            select o.Id).CountAsync(ct);
        var submitted = data.Read<Submission>();
        var assessments = await (from x in owned join a in data.Read<Assessment>() on x.Offering.Id equals a.OfferingId
            where a.Active && a.PublishedUtc != null && a.DueUtc != null && a.CutoffUtc != null
            select new { Assessment = new Assessment { Id = a.Id, OfferingId = a.OfferingId, Title = a.Title, Active = a.Active,
                    PublishedUtc = a.PublishedUtc, OpensUtc = a.OpensUtc, DueUtc = a.DueUtc, CutoffUtc = a.CutoffUtc,
                    VisibleUntilUtc = a.VisibleUntilUtc }, x.Term, Course = x.Course.Title, IsQuiz = a.QuizSpec != null,
                Submitted = submitted.Any(s => s.AssessmentId == a.Id && s.EnrollmentId == x.Enrollment.Id) }).ToArrayAsync(ct);
        var configured = assessments.Where(x => AssignmentPolicies.Configured(x.Assessment, x.Term)).ToArray();
        var agenda = configured.Where(x => !x.Submitted && AssignmentPolicies.Status(now, x.Assessment, x.Term) is
                (AssignmentStatus.Open or AssignmentStatus.Extended or AssignmentStatus.Upcoming))
            .Select(x => new StudentAgendaItem(x.Assessment.Id, x.Assessment.OfferingId, x.Assessment.Id,
                x.IsQuiz ? "quiz" : "assignment", x.Assessment.Title + " · " + x.Course,
                AssignmentPolicies.Deadline(x.Assessment))).ToList();
        agenda.AddRange(await Feedback(owned).ToArrayAsync(ct));
        if (access.HasStudent(LmsPermissions.Calendar)) agenda.AddRange(await Events(owned, now, ct));
        return new(brand, actor.DisplayName, studyLabel, titles, total, configured.Count(x => !x.IsQuiz), offered, unread,
            page, Size, cards.ToArray(), agenda.OrderBy(x => x.DeadlineUtc ?? DateTimeOffset.MaxValue).ThenBy(x => x.Title).ThenBy(x => x.Id).ToArray());
    }

    private IQueryable<StudentAgendaItem> Feedback(IQueryable<Owned> owned, Guid[]? ids = null)
    {
        var grades = data.Read<AssessmentGrade>().Where(g => g.Published);
        var visibleGrades = ids is null ? grades : grades.Where(g => ids.Contains(g.Id));
        var seen = Seen("feedback");
        return from x in owned join a in data.Read<Assessment>() on x.Offering.Id equals a.OfferingId
               join s in data.Read<Submission>() on new { AssessmentId = a.Id, EnrollmentId = x.Enrollment.Id } equals new { s.AssessmentId, s.EnrollmentId }
               join g in visibleGrades on s.Id equals g.SubmissionId
               where !grades.Any(later => later.SubmissionId == s.Id && later.Revision > g.Revision) && !seen.Any(r => r.ItemId == g.Id)
               select new StudentAgendaItem(g.Id, a.OfferingId, a.Id, "feedback", a.Title + " · " + x.Course.Title, null);
    }

    private async Task<StudentAgendaItem[]> Events(IQueryable<Owned> owned, DateTimeOffset now, CancellationToken ct)
    {
        var seen = Seen("event");
        var until = now.AddDays(100);
        var chapters = await (from x in owned join c in data.Read<Chapter>() on x.Offering.Id equals c.OfferingId
            let key = c.StableChapterId ?? c.Id
            where c.Active && !c.Retired && c.PendingBaseId == null && c.PublishedUtc != null &&
                c.VisibleFromUtc > now && c.VisibleFromUtc < until && c.VisibleFromUtc < x.Term.EndsUtc && !seen.Any(r => r.ItemId == key)
            select new StudentAgendaItem(key, c.OfferingId, null, "event", "باز شدن فصل · " + c.Title + " · " + x.Course.Title,
                c.VisibleFromUtc)).ToArrayAsync(ct);
        var drop = await owned.Where(x => x.Term.DropClosesUtc > now && x.Term.DropClosesUtc < until &&
                !seen.Any(r => r.ItemId == x.Offering.Id))
            .Select(x => new StudentAgendaItem(x.Offering.Id, x.Offering.Id, null, "event", "پایان حذف و اضافه · " + x.Course.Title,
                x.Term.DropClosesUtc)).ToArrayAsync(ct);
        return [.. chapters, .. drop];
    }

    public async Task<bool> Mark(StudentDashboardReceipt input, CancellationToken ct)
    {
        if (input.Ids is not { Length: > 0 and <= 100 } || input.Kind is not ("chat" or "discussion" or "event" or "feedback"))
            throw LmsError.Invalid("نوع یا تعداد موارد معتبر نیست.");
        await using var tx = await data.Transaction(ct);
        await access.AsStudent(input.Kind is "chat" or "discussion" ? LmsPermissions.Chat : LmsPermissions.Learn, ct);
        var now = data.Now;
        var current = await access.ActiveStudy(ct);
        var active = current is { Cohort.Active: true } ? current : null;
        var ids = input.Ids.Distinct().ToArray();
        Guid[] valid;
        if (input.Kind == "chat")
            valid = active is null ? [] : await CohortMessages(active.Cohort.Id).Where(id => ids.Contains(id)).ToArrayAsync(ct);
        else if (input.Kind == "discussion")
            valid = await DiscussionMessages(active?.Record.Id, now).Where(id => ids.Contains(id)).ToArrayAsync(ct);
        else if (active is null) valid = [];
        else if (input.Kind == "feedback")
            valid = (await Feedback(Own(active.Record.Id, now), ids).ToArrayAsync(ct)).Select(x => x.Id).ToArray();
        else
        {
            if (!access.HasStudent(LmsPermissions.Calendar)) throw LmsError.Denied();
            valid = (await Events(Own(active.Record.Id, now), now, ct)).Where(x => ids.Contains(x.Id)).Select(x => x.Id).ToArray();
        }
        var prior = (await Seen(input.Kind).Where(r => ids.Contains(r.ItemId)).Select(r => r.ItemId).ToArrayAsync(ct)).ToHashSet();
        var actor = access.ActorId;
        foreach (var id in valid.Distinct().Where(id => !prior.Contains(id)))
            data.Db.Add(new StudentDashboardSeen { UserId = actor, Kind = input.Kind, ItemId = id });
        return await data.Finish(tx, true, null, ct);
    }
}
