using System.Net;
using System.Security.Claims;
using System.Text.Json;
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
    public async Task TeacherAiUsesPublishedScopeAndWritesOnlyAnAtomicDraft()
    {
        var now = new DateTimeOffset(2026, 11, 26, 8, 0, 0, TimeSpan.Zero);
        var fake = new TeacherAiHttp();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        services.AddSingleton<TimeProvider>(new Clock { Now = now });
        services.AddSingleton<IHostEnvironment>(new LearningTestEnvironment());
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddApplication(); services.AddInfrastructure(Isolated()); services.AddUniversityLms();
        services.AddSingleton<IHttpClientFactory>(fake);
        await using var host = services.BuildServiceProvider();
        await using var scope = host.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var http = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        async Task<T> As<T>(Guid user, Func<ITeacherAi, Task<T>> action)
        {
            http.HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", user.ToString())], "test")) };
            await using var request = host.CreateAsyncScope();
            try { return await action(request.ServiceProvider.GetRequiredService<ITeacherAi>()); }
            finally { http.HttpContext = null; }
        }
        try
        {
            await db.Database.MigrateAsync();
            await host.SeedCompletionCatalogAsync(); await host.SeedUniversityLmsAsync();
            var lead = User(); lead.OrganizationalCode = "0001";
            var co = User(); co.OrganizationalCode = "0002";
            var faculty = new Faculty { Code = "AI-TEST", Title = "آزمون", Active = true };
            var major = new Major { FacultyId = faculty.Id, Code = "AI-M", Title = "آزمون", Active = true };
            var course = new CatalogCourse { FacultyId = faculty.Id, MajorId = major.Id, Code = "AI-01", Title = "درس آزمون", Active = true };
            var term = new Term { Year = 1405, Season = TermSeason.Mehr, StartsUtc = now.AddDays(-3), EndsUtc = now.AddDays(10),
                EnrollOpensUtc = now.AddDays(-3), EnrollClosesUtc = now.AddDays(2), DropOpensUtc = now, DropClosesUtc = now.AddDays(3), Active = true };
            Offering OfferingFor(Guid instructor, string group) => new() { CourseId = course.Id, LeadId = instructor, TermId = term.Id,
                OwnerMajorId = major.Id, GroupCode = group, Audience = OfferingAudience.Specialized, Active = true, DraftIntroduction = "معرفی قبلی" };
            var offering = OfferingFor(lead.Id, "1"); var other = OfferingFor(co.Id, "2");
            var settings = new AiProviderSetting { TeacherSuggestionsEnabled = true, Model = "fixture",
                ProtectedApiKey = host.GetRequiredService<IDataProtectionProvider>().CreateProtector("LMS.AvalAI.ApiKey.v1").Protect("fixture-key") };
            db.AddRange(lead, co, faculty, major, course, term, offering, other, settings,
                new CoTeacher { OfferingId = offering.Id, InstructorId = co.Id, Active = true },
                new InstructorProfile { Id = lead.Id, MajorId = major.Id, Active = true }, new InstructorProfile { Id = co.Id, MajorId = major.Id, Active = true });
            await db.SaveChangesAsync();
            Assert.Equal(409, (await Assert.ThrowsAsync<UseCaseException>(() => As(lead.Id, s => s.Prepare(offering.Id, default)))).StatusCode);
            Assert.Equal(404, (await Assert.ThrowsAsync<UseCaseException>(() => As(lead.Id, s => s.Prepare(other.Id, default)))).StatusCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<UseCaseException>(() => As(co.Id, s => s.Prepare(offering.Id, default)))).StatusCode);
            Assert.Equal(0, fake.Calls);
            var document = new SyllabusDocument(1, new(course.Code, course.Title, "", "", "", 1, 0, 1, 0, "", ""),
                [new("one", null, 1, "theory", "بند اول", "متن بند", 1)], [], [], []);
            CourseSyllabusVersion Version(int n, bool published) => new() { CourseId = course.Id, Number = n,
                SourceUploadId = Guid.NewGuid(), SchemaVersion = 1, DocumentJson = JsonSerializer.Serialize(document), CreatedBy = lead.Id,
                CreatedUtc = now, PublishedUtc = published ? now : null };
            var source = Version(1, true); var next = Version(2, false);
            db.AddRange(source, next); await db.SaveChangesAsync();
            var prep = await As(lead.Id, s => s.Prepare(offering.Id, default));
            Assert.Equal(source.Id, prep.VersionId);
            TeacherAiGenerate Input(TeacherAiPreparation p, bool consent = true) => new(p.Revision, p.VersionId, null, consent);
            Assert.Equal(400, (await Assert.ThrowsAsync<UseCaseException>(() => As(lead.Id, s => s.Generate(offering.Id, Input(prep, false), default)))).StatusCode);
            Assert.Equal(0, fake.Calls);
            var first = await As(lead.Id, s => s.Generate(offering.Id, Input(prep), default));
            Assert.False(await db.Set<Chapter>().AnyAsync());
            Assert.Equal(403, (await Assert.ThrowsAsync<UseCaseException>(() => As(co.Id, s => s.Apply(other.Id, new(first.Ticket, first.Outline), default)))).StatusCode);
            next.PublishedUtc = now; await db.SaveChangesAsync();
            Assert.Equal(409, (await Assert.ThrowsAsync<UseCaseException>(() => As(lead.Id, s => s.Apply(offering.Id, new(first.Ticket, first.Outline), default)))).StatusCode);
            var newer = await As(lead.Id, s => s.Prepare(offering.Id, default));
            var second = await As(lead.Id, s => s.Generate(offering.Id, Input(newer), default));
            var changed = second.Outline with { Chapters = [second.Outline.Chapters[0] with { Title = "ویرایش مدرس" }] };
            var bad = changed with { Chapters = [.. changed.Chapters, changed.Chapters[0] with { Lessons = [] }] };
            Assert.Equal(400, (await Assert.ThrowsAsync<UseCaseException>(() => As(lead.Id, s => s.Apply(offering.Id, new(second.Ticket, bad), default)))).StatusCode);
            Assert.False(await db.Set<Chapter>().AnyAsync());
            Assert.False(await db.Set<Lesson>().AnyAsync());
            var saved = await As(lead.Id, s => s.Apply(offering.Id, new(second.Ticket, changed), default));
            Assert.NotEqual(newer.Revision, saved.Revision);
            var chapter = await db.Set<Chapter>().AsNoTracking().SingleAsync();
            Assert.Equal(offering.Id, chapter.OfferingId); Assert.Null(chapter.PublishedUtc); Assert.Equal("ویرایش مدرس", chapter.Title);
            Assert.Equal(chapter.Id, (await db.Set<Lesson>().AsNoTracking().SingleAsync()).ChapterId);
            Assert.False(await db.Set<LearningMaterial>().AnyAsync());
            var updated = await db.Set<Offering>().AsNoTracking().SingleAsync(x => x.Id == offering.Id);
            Assert.Equal("معرفی قبلی", updated.DraftIntroduction); Assert.Null(updated.PublishedIntroduction);
            Assert.Equal(409, (await Assert.ThrowsAsync<UseCaseException>(() => As(lead.Id, s => s.Apply(offering.Id, new(second.Ticket, changed), default)))).StatusCode);
            Assert.Equal(2, fake.Calls);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private sealed class TeacherAiHttp : HttpMessageHandler, IHttpClientFactory
    {
        public int Calls { get; private set; }
        public HttpClient CreateClient(string name) => name == "LmsAvalai" ? new HttpClient(this, false) : throw new InvalidOperationException(name);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            const string result = """{"introduction":"پیشنهاد معرفی","chapters":[{"title":"فصل","summary":"خلاصه","references":[1],"lessons":[{"title":"درسک","summary":"خلاصه","references":[1]}]}]}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(
                JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = result }, finish_reason = "stop" } } })) });
        }
    }
}
