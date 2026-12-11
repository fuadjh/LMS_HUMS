using System.Security.Claims;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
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
    public async Task PrivateVideoReminderSharesOnlyRangeAndProtectsVoice()
    {
        var now = new DateTimeOffset(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);
        var clock = new Clock { Now = now };
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        services.AddSingleton<TimeProvider>(clock);
        var storage = Path.Combine(Path.GetTempPath(), "RA_Learning_" + Guid.NewGuid().ToString("N"));
        services.AddSingleton<IHostEnvironment>(new LearningTestEnvironment());
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["Lms:PrivateFilesPath"] = storage }).Build());
        services.AddApplication(); services.AddInfrastructure(Isolated()); services.AddUniversityLms();
        await using var host = services.BuildServiceProvider();
        await using var scope = host.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var http = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        try
        {
            await db.Database.MigrateAsync();
            await host.SeedCompletionCatalogAsync(); await host.SeedUniversityLmsAsync();
            var lead = User(); lead.OrganizationalCode = "0001"; var pupil = User(); var visitor = User(); var admin = User(); admin.IsPlatformSuperAdmin = true;
            var co = User(); co.OrganizationalCode = "0002";
            var faculty = new Faculty { Code = "LEARN", Title = "آزمون", Active = true };
            var major = new Major { FacultyId = faculty.Id, Code = "M", Title = "آزمون رشته", Active = true };
            var degree = await db.Set<Degree>().FirstAsync();
            var program = new AcademicProgram { MajorId = major.Id, DegreeId = degree.Id, Active = true };
            var cohort = new Cohort { ProgramId = program.Id, Year = 1405, Season = TermSeason.Mehr, Active = true };
            var baseCourse = new CatalogCourse { FacultyId = faculty.Id, MajorId = major.Id, Code = "01", Title = "آزمون محتوا", Active = true };
            var term = new Term { Year = 1405, Season = TermSeason.Mehr, StartsUtc = now.AddDays(-3), EndsUtc = now.AddDays(10),
                EnrollOpensUtc = now.AddDays(-3), EnrollClosesUtc = now.AddDays(2), DropOpensUtc = now, DropClosesUtc = now.AddDays(3), Active = true };
            var o = new Offering { CourseId = baseCourse.Id, LeadId = lead.Id, TermId = term.Id, OwnerMajorId = major.Id,
                GroupCode = "1", Audience = OfferingAudience.Specialized, Active = true, VisibleUtc = now.AddDays(-2), PublishedUtc = now.AddDays(-2) };
            var ch = new Chapter { OfferingId = o.Id, Title = "فصل قدیمی", Position = 1, PublishedUtc = now.AddDays(-2), Active = true };
            var old = new Lesson { ChapterId = ch.Id, Position = 1, Title = "درس قدیمی", Body = "متن قدیمی محفوظ", Active = true };
            var later = new Lesson { ChapterId = ch.Id, Position = 2, Title = "درس زمان‌دار", Body = "متن زمان‌دار", Summary = "خلاصهٔ زمان‌دار", Active = true,
                VisibleFromUtc = now.AddDays(1) };
            var unpublished = new Chapter { OfferingId = o.Id, Position = 2, Title = "فصل نامرئی", Active = true };
            db.AddRange(lead, pupil, visitor, admin, co, faculty, major, program, cohort, baseCourse, term, o, ch, old, later, unpublished,
                new CoTeacher { OfferingId = o.Id, InstructorId = co.Id, Active = true, CanPublish = true },
                new InstructorProfile { Id = co.Id, MajorId = major.Id, Active = true },
                new InstructorProfile { Id = lead.Id, MajorId = major.Id, Active = true }, new StudentProfile { Id = pupil.Id, Active = true },
                new StudentProfile { Id = visitor.Id, Active = true },
                new StudyRecord { StudentId = pupil.Id, CohortId = cohort.Id, Number = "fixture-lrn-1", OpenedUtc = now.AddDays(-6) },
                new StudyRecord { StudentId = visitor.Id, CohortId = cohort.Id, Number = "fixture-lrn-2", OpenedUtc = now.AddDays(-6) });
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            Task<T> As<T>(Guid actor, IRequest<T> request) => InScope(actor, sp => sp.GetRequiredService<ISender>().Send(request));
            async Task<T> InScope<T>(Guid actor, Func<IServiceProvider, Task<T>> action)
            {
                http.HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor.ToString())], "test")) };
                await using var requestScope = host.CreateAsyncScope();
                try { return await action(requestScope.ServiceProvider); }
                finally { http.HttpContext = null; }
            }
            async Task<FileRow> Upload(Guid who, Guid target, MediaPurpose purpose, string name, byte[] bytes)
            {
                var ticket = await As(who, new StartLmsUploadCommand(new(target, purpose, name, bytes.Length)));
                Assert.Equal(UploadState.Pending, ticket.State);
                using var stream = new MemoryStream(bytes);
                return await InScope(who, sp => sp.GetRequiredService<ILmsFileTransport>().ReceiveAsync(ticket.TrackingId, stream, bytes.Length, default));
            }
            async Task<string> ReadFile(Guid who, Guid id) => await InScope(who, async sp =>
            {
                var file = await sp.GetRequiredService<ILmsFileTransport>().DownloadAsync(id, default);
                await using var bytes = file.Body;
                return file.ContentType;
            });
            var enrollment = await As(pupil.Id, new JoinOfferingCommand(o.Id));

            _ = await As(visitor.Id, new JoinOfferingCommand(o.Id));
            const string persian = "1\n00:00:01,000 --> 00:00:02,000\nآزمایش فارسی";
            const string english = "WEBVTT\n\n00:01.000 --> 00:02.000\nEnglish";
            var video = await Upload(lead.Id, o.Id, MediaPurpose.CurriculumFile, "video.mp4", new byte[] { 0,0,0,16,102,116,121,112,105,115,111,109,0,0,0,0 });
            var w = await As(lead.Id, new GetLearningTeacherQuery(o.Id));
            var rev = (await As(lead.Id, new SaveLearningCommand(o.Id, new(w.Revision, LearningEditKind.Chapter, ch.Id,
                Title: ch.Title, Summary: "خلاصه")))).Revision;
            rev = (await As(lead.Id, new SaveLearningCommand(o.Id, new(rev, LearningEditKind.Lesson, ch.Id, old.Id,
                Title: old.Title, Summary: "خلاصه درسک")))).Revision;
            rev = (await As(lead.Id, new SaveLearningCommand(o.Id, new(rev, LearningEditKind.Lesson, ch.Id, later.Id,
                Title: later.Title, Summary: "خلاصه", OpensUtc: later.VisibleFromUtc)))).Revision;
            foreach (var l in new[] { old, later })
            {
                rev = (await As(lead.Id, new SaveLearningCommand(o.Id, new(rev, LearningEditKind.Material, ch.Id, l.Id, l.Id,
                    Title: l.Title, Summary: "توضیح", Body: l.Body, MaterialKind: LearningKind.Text)))).Revision;
            }
            rev = (await As(lead.Id, new SaveLearningCommand(o.Id, new(rev, LearningEditKind.Introduce, Summary: "معرفی")))).Revision;
            var savedVideo = await As(lead.Id, new SaveLearningCommand(o.Id, new(rev, LearningEditKind.Material, ch.Id, old.Id,
                Title: "ویدئو", Summary: "شرح", MaterialKind: LearningKind.Video, MediaId: video.Id, SubtitleFa: persian, SubtitleEn: english)));
            var key = savedVideo.MaterialKey!.Value;
            await Assert.ThrowsAsync<UseCaseException>(() => As(pupil.Id, new GetLearningMaterialQuery(o.Id, "student", old.Id, key)));
            var released = await As(lead.Id, new PublishLearningCommand(o.Id, new(savedVideo.Revision, ch.Id)));
            var read = await As(pupil.Id, new GetLearningMaterialQuery(o.Id, "student", old.Id, key));
            Assert.Equal(persian, read.SubtitleFa); Assert.Equal(english, read.SubtitleEn);
            var range = new VideoRange(old.Id, key, video.Id, 1, 2);
            Task<T> Note<T>(Guid actor, Func<IVideoReminders, Task<T>> action) => InScope(actor, sp => action(sp.GetRequiredService<IVideoReminders>()));
            var item = await Note(pupil.Id, x => x.Save(o.Id, new(range, "یادداشت خصوصی"), default));
            Assert.Empty(await Note(visitor.Id, x => x.List(o.Id, default)));
            await Assert.ThrowsAsync<UseCaseException>(() => Note(visitor.Id, x => x.Remove(o.Id, item.Id, default)));
            Task<Guid> Post(Guid author, string view, CourseDiscussionPost input) => As(author, new PostOfferingDiscussionCommand(o.Id, view, input));
            Task<CourseDiscussionPage> Room(Guid author, string view) => As(author, new GetOfferingDiscussionQuery(o.Id, view, 1));
            await Assert.ThrowsAsync<UseCaseException>(() => Post(visitor.Id, "student", new("دسترسی غیرمجاز", ReminderId: item.Id)));
            var message = await Post(pupil.Id, "student", new("سؤال جداگانه", ReminderId: item.Id));
            Assert.Empty((await Room(visitor.Id, "student")).Rows);
            Assert.Empty((await Room(co.Id, "teacher")).Rows);
            var thread = Assert.Single((await Room(lead.Id, "teacher")).Rows);
            Assert.True(thread.Private); Assert.NotNull(thread.Clip); Assert.Equal(range, thread.Clip!.Range);
            Assert.Equal("سؤال جداگانه", thread.Text);
            var voice = await Upload(lead.Id, o.Id, MediaPurpose.DiscussionVoice, "voice.wav", DiscussionWave());
            await Assert.ThrowsAsync<UseCaseException>(() => ReadFile(pupil.Id, voice.Id));
            _ = await Post(lead.Id, "teacher", new("بازخورد", VoiceId: voice.Id, ReplyToId: message));
            Assert.Equal("audio/wav", await ReadFile(pupil.Id, voice.Id));
            await Assert.ThrowsAsync<UseCaseException>(() => ReadFile(visitor.Id, voice.Id));
            await Assert.ThrowsAsync<UseCaseException>(() => ReadFile(co.Id, voice.Id));
            await Assert.ThrowsAsync<UseCaseException>(() => Post(visitor.Id, "student", new("بدون مجوز", ReplyToId: message)));
            Assert.True(await Note(pupil.Id, x => x.Remove(o.Id, item.Id, default)));
            Assert.Empty(await Note(pupil.Id, x => x.List(o.Id, default)));
            Assert.Contains((await Room(pupil.Id, "student")).Rows, m => m.Clip?.Range == range);
            var draft = await As(lead.Id, new SaveLearningCommand(o.Id, new(released.Revision, LearningEditKind.Material, ch.Id, old.Id, key,
                Title: "ویدئو", Summary: "شرح", SubtitleFa: "")));
            Assert.Equal(persian, (await As(pupil.Id, new GetLearningMaterialQuery(o.Id, "student", old.Id, key))).SubtitleFa);
            _ = await As(lead.Id, new PublishLearningCommand(o.Id, new(draft.Revision, ch.Id)));
            Assert.Null((await As(pupil.Id, new GetLearningMaterialQuery(o.Id, "student", old.Id, key))).SubtitleFa);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
            if (Directory.Exists(storage)) Directory.Delete(storage, recursive: true);
        }
    }

    private static byte[] DiscussionWave()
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
        return wave;
    }
}
