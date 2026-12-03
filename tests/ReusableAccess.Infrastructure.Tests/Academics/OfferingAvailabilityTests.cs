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
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure;
using ReusableAccess.Infrastructure.Academics;
using ReusableAccess.Infrastructure.Persistence;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed partial class LmsPersistenceTests
{
    [AcademicSqlFact]
    public async Task OfficialEnrollmentWindowIsIndependentOfPublicationAndStudentActivitiesStartWithTerm()
    {
        var start = new DateTimeOffset(2027, 2, 1, 8, 0, 0, TimeSpan.Zero);
        var opens = start.AddDays(-3);
        var closes = start.AddDays(-1);
        var due = start.AddDays(2);
        var clock = new Clock { Now = opens.AddMinutes(-1) };
        var storage = Path.Combine(Path.GetTempPath(), "RA_Stage04_" + Guid.NewGuid().ToString("N"));
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        services.AddSingleton<IHostEnvironment>(new LearningTestEnvironment());
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Lms:PrivateFilesPath"] = storage }).Build());
        services.AddApplication();
        services.AddInfrastructure(Isolated());
        services.AddUniversityLms();
        await using var host = services.BuildServiceProvider();
        await using var scope = host.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var http = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();

        async Task<T> InScope<T>(Guid actor, Func<IServiceProvider, Task<T>> action)
        {
            http.HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor.ToString())], "test"))
            };
            await using var request = host.CreateAsyncScope();
            try { return await action(request.ServiceProvider); }
            finally { http.HttpContext = null; }
        }
        Task<T> As<T>(Guid actor, IRequest<T> request) => InScope(actor, sp => sp.GetRequiredService<ISender>().Send(request));
        Task<string> ReadFile(Guid actor, Guid id) => InScope(actor, async sp =>
        {
            var result = await sp.GetRequiredService<ILmsFileTransport>().DownloadAsync(id, default);
            await using var stream = result.Body;
            return result.ContentType;
        });
        static async Task Fails(int status, Func<Task> call)
            => Assert.Equal(status, (await Assert.ThrowsAsync<UseCaseException>(call)).StatusCode);

        try
        {
            await db.Database.MigrateAsync();
            await host.SeedCompletionCatalogAsync();
            await host.SeedUniversityLmsAsync();
            var teacher = User();
            var student = User();
            var late = User();
            var otherCohort = User();
            var admin = User(); admin.IsPlatformSuperAdmin = true;
            var faculty = new Faculty { Code = "STAGE04", Title = "دانشکده آزمون", Active = true };
            var major = new Major { FacultyId = faculty.Id, Code = "S04", Title = "رشته آزمون", Active = true };
            var degree = await db.Set<Degree>().FirstAsync();
            var program = new AcademicProgram { MajorId = major.Id, DegreeId = degree.Id, Active = true };
            var allowed = new Cohort { ProgramId = program.Id, Year = 1405, Season = TermSeason.Mehr, Active = true };
            var excluded = new Cohort { ProgramId = program.Id, Year = 1404, Season = TermSeason.Mehr, Active = true };
            var course = new CatalogCourse { FacultyId = faculty.Id, MajorId = major.Id, Code = "04", Title = "درس آزمون", Active = true };
            var term = new Term { Year = 1405, Season = TermSeason.Bahman, StartsUtc = start, EndsUtc = start.AddDays(30),
                EnrollOpensUtc = opens, EnrollClosesUtc = closes, DropOpensUtc = start, DropClosesUtc = start.AddDays(3), Active = true };
            var offering = new Offering { CourseId = course.Id, LeadId = teacher.Id, TermId = term.Id, OwnerMajorId = major.Id,
                GroupCode = "0401", Audience = OfferingAudience.Specialized, Active = true, VisibleUtc = start.AddDays(20) };
            var chapter = new Chapter { OfferingId = offering.Id, Title = "فصل منتشرشده", Active = true, Position = 1, PublishedUtc = opens };
            var draftChapter = new Chapter { OfferingId = offering.Id, Title = "پیش‌نویس خصوصی", Active = true, Position = 2 };
            var lesson = new Lesson { ChapterId = chapter.Id, Title = "درسک", Body = "متن آزمون", Active = true, Position = 1 };
            var bytes = "%PDF- test fixture"u8.ToArray();
            var file = new Media { OwnerId = teacher.Id, TargetId = lesson.Id, Purpose = MediaPurpose.LessonMaterial,
                Extension = ".pdf", Name = "sample.pdf", Bytes = bytes.Length, CreatedUtc = opens };
            Directory.CreateDirectory(storage);
            await File.WriteAllBytesAsync(Path.Combine(storage, file.Id.ToString("N") + ".blob"), bytes);
            db.AddRange(teacher, student, late, otherCohort, admin, faculty, major, program, allowed, excluded, course, term,
                offering, chapter, draftChapter, lesson, file,
                new LessonFile { LessonId = lesson.Id, MediaId = file.Id, Position = 1 },
                new OfferingCohort { OfferingId = offering.Id, CohortId = allowed.Id },
                new InstructorProfile { Id = teacher.Id, MajorId = major.Id, Active = true },
                new StudentProfile { Id = student.Id, Active = true }, new StudentProfile { Id = late.Id, Active = true },
                new StudentProfile { Id = otherCohort.Id, Active = true },
                new StudyRecord { StudentId = student.Id, CohortId = allowed.Id, Number = "ST04-01", OpenedUtc = opens.AddDays(-20) },
                new StudyRecord { StudentId = late.Id, CohortId = allowed.Id, Number = "ST04-02", OpenedUtc = opens.AddDays(-20) },
                new StudyRecord { StudentId = otherCohort.Id, CohortId = excluded.Id, Number = "ST04-03", OpenedUtc = opens.AddDays(-20) });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var list = new GetOfferingsQuery(new("student", null, null, false, null));
            var summary = new GetOfferingQuery(offering.Id, "student");
            var curriculum = new GetLearningCurriculumQuery(offering.Id, "student");
            var assignments = new GetOfferingAssignmentsQuery(offering.Id, "student");
            var discussion = new GetOfferingDiscussionQuery(offering.Id, "student", 1);
            var dates = new GetLmsCalendarQuery("student", start, start.AddDays(5));
            Assert.Empty(await As(student.Id, list));
            await Fails(404, () => As(student.Id, summary));
            await Fails(404, () => As(student.Id, new JoinOfferingCommand(offering.Id)));

            clock.Now = opens;
            var row = Assert.Single(await As(student.Id, list));
            Assert.True(row.CanEnroll);
            Assert.Equal(start, row.TermStartsUtc);
            Assert.Empty(await As(otherCohort.Id, list));
            await Fails(404, () => As(otherCohort.Id, new JoinOfferingCommand(offering.Id)));
            var enrollment = await As(student.Id, new JoinOfferingCommand(offering.Id));
            Assert.True(enrollment.Changed);
            Assert.False((await As(student.Id, new JoinOfferingCommand(offering.Id))).Changed);
            Assert.True((await As(admin.Id, new GetOfferingQuery(offering.Id, "admin"))).Offering.AllocationLocked);
            await Fails(409, () => As(admin.Id, new SaveOfferingCommand(new(offering.Id, course.Id, term.Id,
                teacher.Id, major.Id, "0402", OfferingAudience.Specialized, [allowed.Id]))));

            var task = await As(teacher.Id, new SaveOfferingAssignmentCommand(offering.Id,
                new(null, null, "تکلیف منتشرشده", "صورت تکلیف", null, null, due)));
            var draftTask = await As(teacher.Id, new SaveOfferingAssignmentCommand(offering.Id,
                new(null, null, "تکلیف پیش‌نویس", "خصوصی", null, null, due)));
            var teacherTask = await As(teacher.Id, new GetOfferingAssignmentQuery(offering.Id, task, "teacher"));
            Assert.True(await As(teacher.Id, new PublishOfferingAssignmentCommand(offering.Id, task, new(teacherTask.Revision))));
            Assert.Empty((await As(student.Id, summary)).Chapters);
            Assert.Empty((await As(student.Id, curriculum)).Chapters);
            await Fails(404, () => As(student.Id, new GetLearningLessonQuery(offering.Id, "student", lesson.Id)));
            await Fails(404, () => ReadFile(student.Id, file.Id));
            Assert.Empty((await As(student.Id, assignments)).Rows);
            await Fails(404, () => As(student.Id, new SubmitAssessmentCommand(task, new("زودهنگام", null))));
            await Fails(404, () => As(student.Id, discussion));
            Assert.Empty(await As(student.Id, dates));

            clock.Now = closes;
            Assert.False(Assert.Single(await As(late.Id, list)).CanEnroll);
            await Fails(409, () => As(late.Id, new JoinOfferingCommand(offering.Id)));
            clock.Now = start;
            Assert.Equal(lesson.Id, Assert.Single(Assert.Single((await As(student.Id, curriculum)).Chapters).Lessons).Id);
            Assert.Equal("application/pdf", await ReadFile(student.Id, file.Id));
            Assert.Empty((await As(late.Id, curriculum)).Chapters);
            await Fails(404, () => ReadFile(late.Id, file.Id));
            Assert.Equal(task, Assert.Single((await As(student.Id, assignments)).Rows).Id);
            await Fails(404, () => As(student.Id, new GetOfferingAssignmentQuery(offering.Id, draftTask, "student")));
            Assert.True((await As(student.Id, new GetOfferingAssignmentQuery(offering.Id, task, "student"))).CanSubmit);
            Assert.True((await As(student.Id, discussion)).CanPost);
            Assert.Contains(await As(student.Id, dates), e => e.Kind == "due" && e.AssessmentId == task);
            _ = await As(student.Id, new SubmitAssessmentCommand(task, new("پاسخ", null)));
            clock.Now = due;
            await Fails(409, () => As(student.Id, new SubmitAssessmentCommand(task, new("دیرهنگام", null))));
            Assert.Null((await db.Set<Offering>().AsNoTracking().SingleAsync(x => x.Id == offering.Id)).PublishedUtc);
        }
        finally
        {
            try { await db.Database.EnsureDeletedAsync(); }
            finally { if (Directory.Exists(storage)) Directory.Delete(storage, recursive: true); }
        }
    }
}
