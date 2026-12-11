using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ReusableAccess.Application;
using ReusableAccess.Application.Academics;
using ReusableAccess.Application.Errors;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure;
using ReusableAccess.Infrastructure.Academics;
using ReusableAccess.Infrastructure.Persistence;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed partial class LmsPersistenceTests
{
    [AcademicSqlFact]
    public async Task StudentDashboardUsesDatedTermsPagesAndOwnActivity()
    {
        var clock = new Clock();
        var start = clock.Now;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        services.AddSingleton<IHostEnvironment>(new LearningTestEnvironment());
        services.AddApplication();
        services.AddInfrastructure(Isolated());
        services.AddUniversityLms();
        await using var host = services.BuildServiceProvider();
        await using var scope = host.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var http = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        async Task<T> As<T>(Guid actor, IRequest<T> request)
        {
            http.HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor.ToString())], "test")) };
            await using var requestScope = host.CreateAsyncScope();
            try { return await requestScope.ServiceProvider.GetRequiredService<ISender>().Send(request); }
            finally { http.HttpContext = null; }
        }
        try
        {
            await db.Database.MigrateAsync();
            await host.SeedCompletionCatalogAsync();
            await host.SeedUniversityLmsAsync();
            var student = User(); var other = User(); var teacher = User(); var admin = User(); admin.IsPlatformSuperAdmin = true;
            var scopedAdmin = User(); var noLmsPanel = User();
            var faculty = new Faculty { Code = "DASH", Title = "Test", Active = true };
            var major = new Major { FacultyId = faculty.Id, Title = "Test", Code = "DASH", Active = true };
            var degree = await db.Set<Degree>().FirstAsync();
            var program = new AcademicProgram { MajorId = major.Id, DegreeId = degree.Id, Active = true };
            var cohort = new Cohort { ProgramId = program.Id, Year = 1405, Season = TermSeason.Mehr, Active = true };
            var study = new StudyRecord { StudentId = student.Id, CohortId = cohort.Id, Number = "SD-A", OpenedUtc = start.AddDays(-20) };
            var peerStudy = new StudyRecord { StudentId = other.Id, CohortId = cohort.Id, Number = "SD-B", OpenedUtc = start.AddDays(-20) };
            var course = new CatalogCourse { Code = "DASH", Title = "درس", MajorId = major.Id, FacultyId = faculty.Id, Active = true };
            Term TermAt(int year, DateTimeOffset time) => new() { Year = year, Season = TermSeason.Mehr, Active = true,
                StartsUtc = time, EndsUtc = time.AddDays(14), DropOpensUtc = time, DropClosesUtc = time.AddDays(2),
                EnrollOpensUtc = time.AddDays(-5), EnrollClosesUtc = time.AddDays(1) };
            var term = TermAt(1405, start); var future = TermAt(1406, start.AddDays(14));
            Offering Offer(Term t, string group, string? color = null) => new() { Active = true, TermId = t.Id, CourseId = course.Id,
                GroupCode = group, Audience = OfferingAudience.General, LeadId = teacher.Id, TitleCardColor = color };
            Enrollment Enroll(Offering o, StudyRecord s) => new() { Status = EnrollmentStatus.Active, OfferingId = o.Id, StudyRecordId = s.Id,
                CreatedUtc = start.AddDays(-1), ChangedUtc = start.AddDays(-1) };
            db.AddRange(student, other, teacher, admin, scopedAdmin, noLmsPanel, faculty, major, program, cohort, study, peerStudy, course, term, future,
                new AcademicGrant { UserId = scopedAdmin.Id, FacultyId = faculty.Id, Active = true },
                new StudentProfile { Id = student.Id, Active = true }, new StudentProfile { Id = other.Id, Active = true },
                new InstructorProfile { Id = teacher.Id, MajorId = major.Id, Active = true });
            var groups = Enumerable.Range(0, 11).Select(i => Offer(term, $"{i:00}", i == 10 ? "#1055CC" : "#123456")).ToArray();
            var enrollments = groups.Select(o => Enroll(o, study)).ToArray();
            db.AddRange(groups); db.AddRange(enrollments);
            var next = Offer(future, "00"); var peerOnly = Offer(term, "15"); var withdrawn = Offer(term, "19");
            var exit = Enroll(withdrawn, study); exit.Status = EnrollmentStatus.WithdrawnByStudent;
            var chapter = new Chapter { OfferingId = groups[10].Id, Title = "فصل", Position = 1, Active = true, PublishedUtc = start };
            var oldLesson = new Lesson { ChapterId = chapter.Id, Title = "نسخهٔ قبلی", Active = false, Position = 3 };
            var lesson = new Lesson { ChapterId = chapter.Id, Title = "قابل نمایش", Body = "متن آموزشی", Active = true, Position = 1, StableLessonId = oldLesson.Id };
            var task = new Assessment { OfferingId = groups[0].Id, Title = "تکلیف", MaxAttempts = 1, MaxScore = 10, Active = true,
                OpensUtc = start, DueUtc = start.AddHours(6), CutoffUtc = start.AddHours(10), PublishedUtc = start };
            var quiz = new Assessment { OfferingId = groups[0].Id, Title = "آزمون", MaxAttempts = 1, MaxScore = 10, Active = true,
                OpensUtc = start, DueUtc = start.AddHours(6), CutoffUtc = start.AddHours(10), PublishedUtc = start, QuizSpec = "{}" };
            var hiddenQuiz = new Assessment { OfferingId = groups[0].Id, Title = "آزمون زمان‌دار", MaxAttempts = 1, MaxScore = 10, Active = true,
                OpensUtc = start.AddHours(1), DueUtc = start.AddHours(6), CutoffUtc = start.AddHours(10), PublishedUtc = start, QuizSpec = "{}" };
            var online = new OnlineClass { OfferingId = groups[0].Id, RequestedBy = teacher.Id, RequestedUtc = start };
            var cancelled = new OnlineClass { OfferingId = groups[0].Id, RequestedBy = teacher.Id, RequestedUtc = start.AddMinutes(-2), EndedUtc = start.AddMinutes(-1), Cancelled = true };
            db.AddRange(quiz, hiddenQuiz, online, cancelled);
            var visibleChat = new CohortMessage { CohortId = cohort.Id, SenderId = other.Id, SentUtc = start, Body = "سلام" };
            var ownChat = new CohortMessage { CohortId = cohort.Id, SenderId = student.Id, RecipientId = other.Id, SentUtc = start, Body = "خصوصی" };
            var discussion = new CourseDiscussionMessage { OfferingId = groups[0].Id, SenderId = teacher.Id, ByInstructor = true, SentUtc = start, Text = "پیام کلاس" };
            var otherDiscussion = new CourseDiscussionMessage { OfferingId = peerOnly.Id, SenderId = teacher.Id, ByInstructor = true, SentUtc = start, Text = "کلاس دیگر" };
            db.AddRange(next, peerOnly, withdrawn, Enroll(next, study), Enroll(peerOnly, peerStudy), exit, chapter, oldLesson, lesson, task, visibleChat, ownChat,
                discussion, otherDiscussion, new Lesson { ChapterId = chapter.Id, Title = "در انتظار بازبینی", Active = true, Position = 2, NeedsAvailabilityReview = true },
                new LessonProgress { EnrollmentId = enrollments[10].Id, LessonId = lesson.StableLessonId!.Value, CompletedUtc = start });
            await db.SaveChangesAsync();
            clock.Now = start.AddMinutes(-1);
            Assert.Empty((await As(student.Id, new GetStudentDashboard(1))).Courses);
            clock.Now = start;
            var first = await As(student.Id, new GetStudentDashboard(1));
            var second = await As(student.Id, new GetStudentDashboard(999));
            Assert.Equal(11, first.CoursesTotal); Assert.Equal(10, first.Courses.Length); Assert.Equal(2, second.Page);
            var last = Assert.Single(second.Courses);
            Assert.Equal(groups[10].Id, last.Id); Assert.Equal("#1055CC", last.Color); Assert.Equal(1, last.Lessons); Assert.Equal(1, last.Completed);
            Assert.Equal(1, last.Materials);
            var firstCourse = Assert.Single(first.Courses.Where(x => x.Id == groups[0].Id));
            Assert.Equal(1, firstCourse.Assignments); Assert.Equal(1, firstCourse.Quizzes); Assert.Equal(1, firstCourse.OnlineClasses);
            Assert.Equal(1, first.AssignmentsTotal); Assert.Contains(first.Agenda, x => x.Id == task.Id && x.Kind == "assignment");
            Assert.Equal(2, first.UnreadTotal);
            Assert.Contains(first.Agenda, x => x.Id == groups[0].Id && x.Kind == "event");
            await As(student.Id, new MarkStudentDashboardSeen(new("event", [groups[0].Id])));
            Assert.DoesNotContain((await As(student.Id, new GetStudentDashboard(1))).Agenda, x => x.Id == groups[0].Id && x.Kind == "event");
            await As(student.Id, new MarkStudentDashboardSeen(new("discussion", [discussion.Id, otherDiscussion.Id])));
            await As(student.Id, new MarkStudentDashboardSeen(new("chat", [visibleChat.Id, ownChat.Id])));
            await As(student.Id, new MarkStudentDashboardSeen(new("chat", [visibleChat.Id])));
            Assert.Equal(0, (await As(student.Id, new GetStudentDashboard(1))).UnreadTotal);
            Assert.Equal(2, await db.Set<StudentDashboardSeen>().CountAsync(x => x.UserId == student.Id && x.Kind != "event"));
            var response = new Submission { EnrollmentId = enrollments[0].Id, AssessmentId = task.Id, SentUtc = clock.Now, Attempt = 1 };
            var grade = new AssessmentGrade { SubmissionId = response.Id, GraderId = teacher.Id, Revision = 1, Score = 9, Published = true, CreatedUtc = start };
            db.AddRange(response, grade); await db.SaveChangesAsync();
            var after = await As(student.Id, new GetStudentDashboard(1));
            Assert.DoesNotContain(after.Agenda, x => x.Id == task.Id); Assert.Contains(after.Agenda, x => x.Id == grade.Id && x.Kind == "feedback");
            await As(student.Id, new MarkStudentDashboardSeen(new("feedback", [grade.Id])));
            Assert.DoesNotContain((await As(student.Id, new GetStudentDashboard(1))).Agenda, x => x.Id == grade.Id);
            Assert.Equal(403, (await Assert.ThrowsAsync<UseCaseException>(() => As(student.Id, new SaveDashboardBranding(new("blocked", null, false))))).StatusCode);
            var logo = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGMIMKsFAAHdAQSJyB75AAAAAElFTkSuQmCC");
            await As(admin.Id, new SaveDashboardBranding(new("دانشگاه آزمون", logo, false)));
            foreach (var panel in new[] { admin.Id, scopedAdmin.Id, teacher.Id, student.Id })
            {
                var branding = await As(panel, new GetPanelBranding());
                Assert.Equal("دانشگاه آزمون", branding.Title);
                Assert.Equal(logo, branding.LogoPng);
            }
            Assert.Equal("دانشگاه آزمون", (await As(student.Id, new GetStudentDashboard(1))).Branding.Title);
            Assert.Equal(403, (await Assert.ThrowsAsync<UseCaseException>(() => As(noLmsPanel.Id, new GetPanelBranding()))).StatusCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<UseCaseException>(() => As(scopedAdmin.Id, new GetDashboardBranding()))).StatusCode);
            await As(admin.Id, new SaveDashboardBranding(new("دانشگاه آزمون", null, true)));
            Assert.Null((await As(teacher.Id, new GetPanelBranding())).LogoPng);
            clock.Now = term.EndsUtc;
            Assert.Equal(next.Id, Assert.Single((await As(student.Id, new GetStudentDashboard(1))).Courses).Id);
            Assert.Equal(1, (await As(student.Id, new GetLearningCurriculumQuery(groups[10].Id, "student"))).VisibleLessons);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
