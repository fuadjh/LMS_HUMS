using System.Buffers.Binary;
using System.Security.Claims;
using System.Text.Json;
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
using ReusableAccess.Domain.Entities;
using ReusableAccess.Infrastructure;
using ReusableAccess.Infrastructure.Academics;
using ReusableAccess.Infrastructure.Persistence;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed partial class LmsPersistenceTests
{
    [AcademicSqlFact]
    public async Task OfferingAssignmentReviewIsScopedAndKeepsGradesPrivateUntilRelease()
    {
        var clock = new Clock();
        var now = clock.Now;
        var path = Path.Combine(Path.GetTempPath(), "RA_Stage07_" + Guid.NewGuid().ToString("N"));
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        services.AddSingleton<IHostEnvironment>(new LearningTestEnvironment());
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Lms:PrivateFilesPath"] = path }).Build());
        services.AddApplication(); services.AddInfrastructure(Isolated()); services.AddUniversityLms();
        await using var host = services.BuildServiceProvider();
        await using var scope = host.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var http = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();

        async Task<T> InRequest<T>(Guid actor, Func<IServiceProvider, Task<T>> action)
        {
            http.HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor.ToString())], "test"))
            };
            await using var request = host.CreateAsyncScope();
            try { return await action(request.ServiceProvider); }
            finally { http.HttpContext = null; }
        }
        Task<T> As<T>(Guid actor, IRequest<T> command) => InRequest(actor, sp => sp.GetRequiredService<ISender>().Send(command));
        Task<string> Download(Guid actor, Guid fileId) => InRequest(actor, async sp =>
        {
            var download = await sp.GetRequiredService<ILmsFileTransport>().DownloadAsync(fileId, default);
            await using var body = download.Body;
            return download.ContentType;
        });
        static async Task Fails(int status, Func<Task> action) =>
            Assert.Equal(status, (await Assert.ThrowsAsync<UseCaseException>(action)).StatusCode);

        try
        {
            await db.Database.MigrateAsync();
            await host.SeedCompletionCatalogAsync(); await host.SeedUniversityLmsAsync();
            var lead = User(); var grader = User(); var noGradeCo = User(); var outside = User(); var admin = User();
            admin.IsPlatformSuperAdmin = true;
            var student = User(); student.DisplayName = "دانشجوی آزمون اول";
            var otherStudent = User(); otherStudent.DisplayName = "دانشجوی آزمون دوم";
            var faculty = new Faculty { Code = "REV", Title = "دانشکدهٔ آزمون", Active = true };
            var major = new Major { FacultyId = faculty.Id, Code = "REV", Title = "رشتهٔ آزمون", Active = true };
            var degree = await db.Set<Degree>().FirstAsync();
            var program = new AcademicProgram { MajorId = major.Id, DegreeId = degree.Id, Active = true };
            var cohort = new Cohort { ProgramId = program.Id, Year = 1405, Season = TermSeason.Mehr, Active = true };
            var course = new CatalogCourse { FacultyId = faculty.Id, MajorId = major.Id, Code = "07", Title = "درس آزمون صف", Active = true };
            var term = new Term { Year = 1405, Season = TermSeason.Mehr, StartsUtc = now.AddDays(-10), EndsUtc = now.AddDays(30),
                EnrollOpensUtc = now.AddDays(-15), EnrollClosesUtc = now.AddDays(-9),
                DropOpensUtc = now.AddDays(-10), DropClosesUtc = now.AddDays(-2), Active = true };
            Offering Group(string code) => new() { TermId = term.Id, CourseId = course.Id, LeadId = lead.Id, OwnerMajorId = major.Id,
                GroupCode = code, Audience = OfferingAudience.Specialized, Active = true };
            var first = Group("07-A"); var second = Group("07-B");
            var study = new StudyRecord { StudentId = student.Id, CohortId = cohort.Id, Number = "0701", OpenedUtc = now.AddDays(-30) };
            var otherStudy = new StudyRecord { StudentId = otherStudent.Id, CohortId = cohort.Id, Number = "0702", OpenedUtc = now.AddDays(-30) };
            Enrollment Registered(Offering offer, StudyRecord record, EnrollmentStatus status = EnrollmentStatus.Active) => new()
            {
                OfferingId = offer.Id, StudyRecordId = record.Id, Status = status, CreatedUtc = now.AddDays(-11), ChangedUtc = now.AddDays(-5)
            };
            var enrolled = Registered(first, study);
            var removed = Registered(first, otherStudy, EnrollmentStatus.RemovedByAdmin);
            var enrolledSecond = Registered(second, otherStudy);
            Assessment TaskIn(Offering offer, string title, decimal max = 20) => new()
            {
                OfferingId = offer.Id, Title = title, Prompt = "صورت نمونه", Rubric = "معیار نمونه", MaxAttempts = 20, MaxScore = max,
                PublishedUtc = now.AddDays(-3), DueUtc = now.AddHours(-2), CutoffUtc = now.AddDays(2), Active = true
            };
            var assignment = TaskIn(first, "تکلیف اصلی"); assignment.ExtensionPenalty = 4;
            var legacy = TaskIn(first, "تکلیف با سقف قدیمی", 100);
            var quiz = TaskIn(first, "آزمون خودکار");
            quiz.QuizSpec = JsonSerializer.Serialize(new[] { new QuizQuestionRow("پرسش", ["الف", "ب", "ج", "د"], 0) });
            var archive = TaskIn(first, "تکلیف بایگانی"); archive.Active = false;
            var assignmentSecond = TaskIn(second, "تکلیف گروه دوم");
            Submission Response(Assessment a, Enrollment e, int attempt, DateTimeOffset sent, decimal? limit = 20, bool late = false) => new()
            {
                AssessmentId = a.Id, EnrollmentId = e.Id, Attempt = attempt, Body = "پاسخ " + attempt,
                SentUtc = sent, IsLate = late, ScoreLimit = limit
            };
            var early = Response(assignment, enrolled, 1, now.AddDays(-1));
            var late = Response(assignment, enrolled, 2, now, 16, true);
            var historical = Response(assignment, removed, 1, now.AddDays(-1));
            var retired = Response(archive, enrolled, 1, now.AddDays(-1));
            var another = Response(assignmentSecond, enrolledSecond, 1, now.AddDays(-1));
            var legacyResponse = Response(legacy, enrolled, 1, now.AddDays(-1), null);
            var quizResponse = Response(quiz, enrolled, 1, now.AddDays(-1));
            var mismatched = Response(assignment, enrolledSecond, 1, now); // Independent FKs; never a row in either queue.
            var oldGrade = new AssessmentGrade { SubmissionId = legacyResponse.Id, GraderId = lead.Id, Revision = 1,
                Published = true, Score = 86, CreatedUtc = now };
            var file = new Media { OwnerId = student.Id, TargetId = assignment.Id, Name = "answer.pdf", Extension = ".pdf",
                Purpose = MediaPurpose.Submission, Bytes = 16, CreatedUtc = now };
            Directory.CreateDirectory(path);
            await File.WriteAllBytesAsync(Path.Combine(path, file.Id.ToString("N") + ".blob"), "%PDF-07 fixture\n"u8.ToArray());

            db.AddRange(lead, grader, noGradeCo, outside, admin, student, otherStudent, faculty, major, program, cohort, course, term,
                first, second, study, otherStudy, enrolled, removed, enrolledSecond, assignment, legacy, quiz, archive, assignmentSecond,
                early, late, historical, retired, another, legacyResponse, quizResponse, mismatched, oldGrade, file,
                new SubmissionFile { SubmissionId = late.Id, MediaId = file.Id },
                new StudentProfile { Id = student.Id, Active = true }, new StudentProfile { Id = otherStudent.Id, Active = true },
                new CoTeacher { OfferingId = first.Id, InstructorId = grader.Id, Active = true, CanGrade = true },
                new CoTeacher { OfferingId = first.Id, InstructorId = noGradeCo.Id, Active = true, CanGrade = false });
            db.AddRange(new[] { lead, grader, noGradeCo, outside }.Select(u => new InstructorProfile { Id = u.Id, MajorId = major.Id, Active = true }));
            db.AddRange(Enumerable.Range(3, 15).Select(i => Response(assignment, enrolled, i, now.AddMinutes(i - 20), 16, true)));
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();

            Task<LmsTableSlice<AssignmentReviewRow>> Queue(Guid actor, bool pending = true, int page = 1, string? search = null, Guid? offer = null)
                => As(actor, new GetOfferingAssignmentReviewQuery(offer ?? first.Id, pending, search, new(page)));
            Task<AssignmentReviewDetail> Detail(Guid actor, Guid id, Guid? offer = null)
                => As(actor, new GetOfferingAssignmentReviewDetailQuery(offer ?? first.Id, id));
            Task<Guid> Grade(Guid actor, Guid id, decimal? score, bool publish = false, int? revision = 0, string? feedback = null, Guid? offer = null,
                Guid? voice = null) => As(actor, new SaveOfferingAssignmentReviewGradeCommand(offer ?? first.Id, id,
                    new AssignmentReviewGradeInput(score, feedback, publish, revision) { VoiceId = voice }));
            async Task<Guid> UploadVoice(Guid actor, Guid target, MediaPurpose purpose)
            {
                var wave = new byte[44 + 6400];
                "RIFF"u8.CopyTo(wave.AsSpan());
                BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(4), wave.Length - 8);
                "WAVEfmt "u8.CopyTo(wave.AsSpan(8));
                BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(16), 16);
                BinaryPrimitives.WriteUInt16LittleEndian(wave.AsSpan(20), 1);
                BinaryPrimitives.WriteUInt16LittleEndian(wave.AsSpan(22), 1);
                BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(24), UploadLimits.VoiceSampleRate);
                BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(28), 2 * UploadLimits.VoiceSampleRate);
                BinaryPrimitives.WriteUInt16LittleEndian(wave.AsSpan(32), 2);
                BinaryPrimitives.WriteUInt16LittleEndian(wave.AsSpan(34), 16);
                "data"u8.CopyTo(wave.AsSpan(36));
                BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(40), wave.Length - 44);
                var ticket = await As(actor, new StartLmsUploadCommand(new(target, purpose, "voice.wav", wave.Length)));
                Assert.Equal(UploadState.Pending, ticket.State);
                await using var body = new MemoryStream(wave);
                var stored = await InRequest(actor, sp => sp.GetRequiredService<ILmsFileTransport>()
                    .ReceiveAsync(ticket.TrackingId, body, wave.Length, default));
                return stored.Id;
            }

            Assert.True((await As(grader.Id, new GetOfferingQuery(first.Id, "teacher", false))).CanReviewAssignments);
            Assert.False((await As(noGradeCo.Id, new GetOfferingQuery(first.Id, "teacher", false))).CanReviewAssignments);
            Assert.False((await As(lead.Id, new GetOfferingQuery(first.Id, "preview", false))).CanReviewAssignments);
            Assert.False((await As(student.Id, new GetOfferingQuery(first.Id, "student", false))).CanReviewAssignments);
            await Fails(403, () => Queue(student.Id));
            await Fails(403, () => Queue(admin.Id));
            await Fails(403, () => Queue(noGradeCo.Id));
            await Fails(404, () => Queue(outside.Id));
            await Fails(404, () => Detail(lead.Id, late.Id, second.Id));
            await Fails(404, () => Grade(lead.Id, late.Id, 10, offer: second.Id));
            await Fails(404, () => Detail(lead.Id, mismatched.Id));
            await Fails(404, () => Grade(lead.Id, quizResponse.Id, 10));
            await Fails(403, () => Grade(noGradeCo.Id, late.Id, 10));

            var head = await Queue(lead.Id);
            Assert.Equal(17, head.Total);
            Assert.Equal(15, head.Rows.Length);
            Assert.Equal(early.Id, head.Rows[0].Id);
            var page2 = await Queue(lead.Id, page: 2);
            Assert.Equal(2, page2.Page);
            Assert.Equal(2, page2.Rows.Length);
            Assert.Equal(late.Id, page2.Rows[^1].Id);
            Assert.Equal(17, (await Queue(lead.Id, search: "۰۷۰۱")).Total);
            Assert.Equal(0, (await Queue(lead.Id, search: "0702")).Total);
            Assert.Equal(another.Id, Assert.Single((await Queue(lead.Id, offer: second.Id)).Rows).Id);
            var historicalDetail = await Detail(lead.Id, historical.Id);
            Assert.False(historicalDetail.CanGrade || historicalDetail.CanRelease);
            Assert.False((await Detail(lead.Id, retired.Id)).CanGrade);
            await Fails(409, () => Grade(lead.Id, historical.Id, 13));
            await Fails(409, () => Grade(lead.Id, retired.Id, 13));

            var work = await Detail(grader.Id, late.Id);
            Assert.True(work.CanGrade && work.CanRelease);
            Assert.Equal("پاسخ 2", work.Attempt.Text);
            Assert.Equal("0701", work.StudentNumber);
            Assert.Equal(16m, work.ReviewLimit);
            Assert.Equal(file.Id, Assert.Single(work.Attempt.Files).Id);
            Assert.Equal("application/pdf", await Download(grader.Id, file.Id));
            await Fails(403, () => Download(noGradeCo.Id, file.Id));
            await Fails(403, () => Download(otherStudent.Id, file.Id));

            await Fails(400, () => Grade(lead.Id, early.Id, null));
            await Fails(400, () => Grade(lead.Id, early.Id, 20.01m));
            await Fails(400, () => Grade(lead.Id, late.Id, -1));
            await Fails(400, () => Grade(lead.Id, late.Id, 16.01m, publish: true));
            await Fails(400, () => Grade(lead.Id, late.Id, 15.001m));
            await Fails(400, () => Grade(lead.Id, late.Id, 15m, revision: null));
            var old = await Detail(lead.Id, legacyResponse.Id);
            Assert.Equal(100m, old.AttemptLimit);
            Assert.Equal(20m, old.ReviewLimit);
            Assert.Equal(86m, Assert.Single(old.Attempt.Grades).Score);
            await Fails(400, () => Grade(lead.Id, legacyResponse.Id, 21, revision: 1));
            // The old native-scale grading route still behaves as before; published history is not converted.
            _ = await As(lead.Id, new SaveAssessmentGradeCommand(legacyResponse.Id, new(90, "مقیاس قبلی")));
            Assert.Equal(86m, (await Detail(lead.Id, legacyResponse.Id)).Attempt.Grades.Single(g => g.Published).Score);

            const string note = "بازخورد اختصاصی";
            _ = await Grade(grader.Id, late.Id, 15.5m, feedback: "پیش‌نویس خصوصی");
            var queuedDraft = (await Queue(lead.Id, page: 2)).Rows.Single(x => x.Id == late.Id);
            Assert.True(queuedDraft.HasGrade); Assert.False(queuedDraft.Published);
            var studentWork = new GetAssessmentWorkQuery(assignment.Id, "student");
            Assert.Empty((await As(student.Id, studentWork)).Single(r => r.Id == late.Id).Grades);
            await Fails(409, () => Grade(lead.Id, late.Id, 16, publish: true));

            // Role operations are independent. Grade-only can draft, but cannot release.
            var teacherRole = await db.Set<Role>().Include(x => x.Permissions).SingleAsync(x => x.Code == LmsPermissions.TeacherRole);
            var release = await db.Set<Permission>().SingleAsync(p => p.Key == LmsPermissions.Release);
            Assert.True(teacherRole.RemovePermission(release.Id));
            await db.SaveChangesAsync();
            Assert.False((await Detail(grader.Id, late.Id)).CanRelease);
            await Fails(403, () => Grade(grader.Id, late.Id, 16, publish: true, revision: 1));
            Assert.True(teacherRole.AddPermission(release));
            await db.SaveChangesAsync();

            _ = await Grade(grader.Id, late.Id, 16, publish: true, revision: 1, feedback: note);
            Assert.Equal(16, (await Queue(lead.Id)).Total);
            Assert.DoesNotContain((await Queue(lead.Id, page: 2)).Rows, x => x.Id == late.Id);
            _ = await Grade(lead.Id, late.Id, 0, revision: 2, feedback: "پیش‌نویس تازه");
            var released = Assert.Single((await As(student.Id, studentWork)).Single(r => r.Id == late.Id).Grades);
            Assert.Equal(2, released.Revision);
            Assert.Equal(16m, released.Score);
            Assert.Equal(note, released.Feedback);
            Assert.DoesNotContain(await As(otherStudent.Id, studentWork), r => r.Id == late.Id);
            var all = await Queue(lead.Id, pending: false, page: 99);
            Assert.Equal(20, all.Total);
            Assert.Equal(2, all.Page);
            Assert.True(all.Rows.Single(x => x.Id == late.Id).Published);
            Assert.Equal(3, (await Detail(lead.Id, late.Id)).Attempt.Grades[0].Revision);

            var voice = await UploadVoice(student.Id, assignment.Id, MediaPurpose.StudentAssignmentVoice);
            await Fails(404, () => Download(student.Id, voice)); // Staged, not a submitted answer.
            var newInput = new AttemptInput("متن باید بماند", [], RequestId: Guid.NewGuid()) { VoiceId = voice };
            var voiceAttempt = await As(student.Id, new SubmitAssessmentCommand(assignment.Id, newInput));
            Assert.Equal(voiceAttempt, await As(student.Id, new SubmitAssessmentCommand(assignment.Id, newInput)));
            await Fails(409, () => As(student.Id, new SubmitAssessmentCommand(assignment.Id, newInput with { RequestId = Guid.NewGuid() })));
            Assert.True(Assert.Single((await Detail(grader.Id, voiceAttempt)).Attempt.Files).IsVoice);
            Assert.Equal("audio/wav", await Download(student.Id, voice));
            Assert.Equal("audio/wav", await Download(grader.Id, voice));
            await Assert.ThrowsAsync<UseCaseException>(() => Download(otherStudent.Id, voice));
            await Assert.ThrowsAsync<UseCaseException>(() => Download(admin.Id, voice));

            var reply = await UploadVoice(grader.Id, voiceAttempt, MediaPurpose.TeacherAssignmentVoice);
            await Fails(404, () => Download(grader.Id, reply));
            await Fails(409, () => Grade(grader.Id, early.Id, 10, voice: reply));
            await Grade(grader.Id, voiceAttempt, 10, voice: reply);
            Assert.Equal(reply, Assert.Single((await Detail(grader.Id, voiceAttempt)).Attempt.Grades).VoiceId);
            await Assert.ThrowsAsync<UseCaseException>(() => Download(student.Id, reply));
            await Grade(grader.Id, voiceAttempt, 10, publish: true, revision: 1, voice: reply);
            Assert.Equal("audio/wav", await Download(student.Id, reply));
            await Assert.ThrowsAsync<UseCaseException>(() => Download(otherStudent.Id, reply));
            await Assert.ThrowsAsync<UseCaseException>(() => Download(admin.Id, reply));

            clock.Now = term.EndsUtc;
            await Fails(404, () => Download(student.Id, voice)); // Even before the maintenance worker runs.
            Assert.Empty((await Detail(lead.Id, voiceAttempt)).Attempt.Files);
            await using (var background = host.CreateAsyncScope())
                Assert.True(await LmsVoiceRetention.Run(background.ServiceProvider.GetRequiredService<LmsData>(),
                    background.ServiceProvider.GetRequiredService<LmsFiles>(), clock.Now, default));
            Assert.False(File.Exists(Path.Combine(path, voice.ToString("N") + ".blob")));
            Assert.False(await db.Set<SubmissionFile>().AnyAsync(x => x.MediaId == voice));
            Assert.False(await db.Set<Media>().AnyAsync(x => x.Id == voice));
            Assert.Equal("متن باید بماند", (await db.Set<Submission>().AsNoTracking().SingleAsync(x => x.Id == voiceAttempt)).Body);
            Assert.Equal("audio/wav", await Download(student.Id, reply));
            Assert.Equal("application/pdf", await Download(student.Id, file.Id));
            Assert.True((await As(lead.Id, new GetOfferingQuery(first.Id, "teacher", false))).CanReviewAssignments);
            Assert.False((await Detail(lead.Id, late.Id)).CanRelease);
            await Fails(409, () => Grade(lead.Id, late.Id, 15, publish: true, revision: 3));
            Assert.Empty(await db.Set<FinalGrade>().AsNoTracking().ToArrayAsync());

            // Count distinct students, not attempts, and ignore a submission tied to another offering.
            db.AddRange(Response(quiz, enrolled, 2, now), Response(quiz, enrolledSecond, 1, now));
            await db.SaveChangesAsync();
            var quizRows = new GetOfferingAssignmentsQuery(first.Id, "teacher");
            Assert.Equal(1, (await As(lead.Id, quizRows)).Rows.Single(row => row.Id == quiz.Id).ParticipantCount!.Value);
            Assert.Null((await As(noGradeCo.Id, quizRows)).Rows.Single(row => row.Id == quiz.Id).ParticipantCount);
        }
        finally
        {
            try { await db.Database.EnsureDeletedAsync(); }
            finally { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); }
        }
    }
}
