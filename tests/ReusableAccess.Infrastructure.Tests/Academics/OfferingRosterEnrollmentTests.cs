using System.Globalization;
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
using ReusableAccess.Domain.Entities;
using ReusableAccess.Domain.Identity;
using ReusableAccess.Infrastructure;
using ReusableAccess.Infrastructure.Academics;
using ReusableAccess.Infrastructure.Identity;
using ReusableAccess.Infrastructure.Persistence;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed partial class LmsPersistenceTests
{
    [AcademicSqlFact]
    public async Task Roster_enrollment_is_scoped_and_applies_only_the_confirmed_ready_rows()
    {
        var instant = new DateTimeOffset(2027, 2, 1, 8, 0, 0, TimeSpan.Zero);
        var clock = new Clock { Now = instant };
        var path = Path.Combine(Path.GetTempPath(), "RA_Stage05_" + Guid.NewGuid().ToString("N"));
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

        async Task<T> AsService<T>(Guid id, Func<IServiceProvider, Task<T>> run)
        {
            http.HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", id.ToString())], "test"))
            };
            await using var request = host.CreateAsyncScope();
            try { return await run(request.ServiceProvider); }
            finally { http.HttpContext = null; }
        }
        Task<T> As<T>(Guid id, IRequest<T> request) => AsService(id, sp => sp.GetRequiredService<ISender>().Send(request));
        static async Task Fails(int code, Func<Task> call) => Assert.Equal(code,
            (await Assert.ThrowsAsync<UseCaseException>(call)).StatusCode);

        try
        {
            await db.Database.MigrateAsync();
            await host.SeedCompletionCatalogAsync(); await host.SeedUniversityLmsAsync();
            var lead = User(); var colleague = User(); var admin = User(); var platform = User();
            platform.IsPlatformSuperAdmin = true;
            var faculty = new Faculty { Code = "ROSTER", Title = "دانشکدهٔ آزمون", Active = true };
            var major = new Major { FacultyId = faculty.Id, Code = "ROST", Title = "رشتهٔ آزمون", Active = true };
            var degree = await db.Set<Degree>().FirstAsync();
            var program = new AcademicProgram { MajorId = major.Id, DegreeId = degree.Id, Active = true };
            var target = new Cohort { ProgramId = program.Id, Year = 1405, Season = TermSeason.Mehr, Active = true };
            var outside = new Cohort { ProgramId = program.Id, Year = 1404, Season = TermSeason.Mehr, Active = true };
            var course = new CatalogCourse { FacultyId = faculty.Id, MajorId = major.Id, Code = "05", Title = "درس آزمون", Active = true };
            var term = new Term { Year = 1405, Season = TermSeason.Bahman, StartsUtc = instant.AddDays(2), EndsUtc = instant.AddDays(90),
                EnrollOpensUtc = instant.AddDays(-1), EnrollClosesUtc = instant.AddDays(1), DropOpensUtc = instant.AddDays(2),
                DropClosesUtc = instant.AddDays(4), Active = true };
            var offer = new Offering { LeadId = lead.Id, CourseId = course.Id, TermId = term.Id, OwnerMajorId = major.Id,
                GroupCode = "05-A", Audience = OfferingAudience.Specialized, Active = true };
            var another = new Offering { LeadId = lead.Id, CourseId = course.Id, TermId = term.Id, OwnerMajorId = major.Id,
                GroupCode = "05-B", Audience = OfferingAudience.Specialized, Active = true };
            db.AddRange(lead, colleague, admin, platform, faculty, major, program, target, outside, course, term, offer, another,
                new InstructorProfile { Id = lead.Id, MajorId = major.Id, Active = true },
                new InstructorProfile { Id = colleague.Id, MajorId = major.Id, Active = true },
                new CoTeacher { OfferingId = offer.Id, InstructorId = colleague.Id, Active = true, CanGrade = true, CanPublish = true },
                new AcademicGrant { UserId = admin.Id, FacultyId = faculty.Id, MajorId = major.Id, Active = true },
                new OfferingCohort { OfferingId = offer.Id, CohortId = target.Id });

            (ApplicationUser User, StudyRecord Study) AddStudent(int n, Guid cohort)
            {
                var user = User(); user.NationalId = RosterTestNationalId(n); user.DisplayName = $"دانشجوی آزمون {n}";
                var record = new StudyRecord { StudentId = user.Id, CohortId = cohort, Number = $"RR-{n}", OpenedUtc = instant.AddDays(-10) };
                db.AddRange(user, record, new StudentProfile { Id = user.Id, Active = true });
                return (user, record);
            }
            var first = AddStudent(1, target.Id);
            var fromExcel = AddStudent(2, target.Id);
            var blocked = AddStudent(3, target.Id);
            var ineligible = AddStudent(4, outside.Id);
            var duplicate = AddStudent(5, target.Id);
            var stale = AddStudent(6, target.Id);
            var older = new StudyRecord { StudentId = blocked.User.Id, CohortId = outside.Id, Number = "RR-OLD",
                OpenedUtc = instant.AddDays(-100), EndedUtc = instant.AddDays(-11) };
            var removed = new Enrollment { OfferingId = offer.Id, StudyRecordId = older.Id, Status = EnrollmentStatus.RemovedByAdmin,
                CreatedUtc = instant.AddDays(-30), ChangedUtc = instant.AddDays(-20) };
            db.AddRange(older, removed);
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            var beforeAccounts = await db.Users.CountAsync();

            Task<RosterEnrollmentResult> Preview(Guid actor, RosterEnrollmentInput input, string view = "teacher", Guid? offering = null)
                => As(actor, new PreviewOfferingRosterEnrollmentQuery(offering ?? offer.Id, view, input));
            Task<RosterEnrollmentResult> Apply(Guid actor, RosterEnrollmentInput input, string view = "teacher", Guid? offering = null)
                => As(actor, new ApplyOfferingRosterEnrollmentCommand(offering ?? offer.Id, view, input));
            async Task Grant(string role, string key)
            {
                var r = await db.Set<Role>().Include(x => x.Permissions).SingleAsync(x => x.Code == role);
                var p = await db.Set<Permission>().SingleAsync(x => x.Key == key);
                Assert.True(r.AddPermission(p));
                await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            }

            var single = new RosterEnrollmentInput(NationalId: first.User.NationalId);
            await Fails(404, () => Preview(lead.Id, single));
            await Grant(LmsPermissions.TeacherRole, LmsPermissions.RosterAdd);
            await Grant(LmsPermissions.MajorRole, LmsPermissions.RosterAdd);
            var details = await As(lead.Id, new GetOfferingQuery(offer.Id, "teacher"));
            Assert.True(details.CanAddToRoster && details.RosterEnrollmentOpen);
            Assert.False(details.CanImportRoster);
            await Fails(404, () => Preview(colleague.Id, single));
            await Fails(404, () => Preview(first.User.Id, single));
            await Fails(404, () => Preview(admin.Id, single));
            Assert.True((await As(admin.Id, new GetOfferingQuery(offer.Id, "admin"))).CanAddToRoster);
            var outsideRow = Assert.Single((await Preview(admin.Id, new(NationalId: ineligible.User.NationalId), "admin")).Rows);
            Assert.Null(outsideRow.StudentName);
            Assert.Equal(RosterEnrollmentState.Rejected, outsideRow.State);
            var candidate = await Preview(lead.Id, single with { NationalId = RosterPersianDigits(first.User.NationalId) });
            Assert.Equal(RosterEnrollmentState.Ready, Assert.Single(candidate.Rows).State);
            Assert.NotNull(candidate.Confirmation);
            Assert.DoesNotContain(first.User.NationalId, Assert.Single(candidate.Rows).MaskedNationalId);
            Assert.Equal(1, await db.Set<Enrollment>().CountAsync());
            await Fails(400, () => Apply(lead.Id, single));
            var approved = single with { Confirmation = candidate.Confirmation };
            await Fails(409, () => Apply(lead.Id, approved, offering: another.Id));
            await Fails(409, () => Apply(platform.Id, approved, "admin"));
            await Fails(409, () => Apply(lead.Id, approved with { NationalId = fromExcel.User.NationalId }));
            clock.Now = instant.AddMinutes(11);
            await Fails(409, () => Apply(lead.Id, approved));
            candidate = await Preview(lead.Id, single);
            approved = single with { Confirmation = candidate.Confirmation };
            Assert.Equal(RosterEnrollmentState.Added, Assert.Single((await Apply(lead.Id, approved)).Rows).State);
            await Fails(409, () => Apply(lead.Id, approved));
            Assert.Equal(RosterEnrollmentState.AlreadyEnrolled, Assert.Single((await Preview(lead.Id, single)).Rows).State);
            await Fails(409, () => As(blocked.User.Id, new JoinOfferingCommand(offer.Id)));

            var staleInput = new RosterEnrollmentInput(NationalId: stale.User.NationalId);
            var staleProof = (await Preview(lead.Id, staleInput)).Confirmation;
            Assert.True((await As(stale.User.Id, new JoinOfferingCommand(offer.Id))).Changed);
            await Fails(409, () => Apply(lead.Id, staleInput with { Confirmation = staleProof }));

            static string Row(int line, string code) => $"<row r='{line}'><c r='A{line}' t='inlineStr'><is><t>{code}</t></is></c></row>";
            var xlsx = Workbook(Row(1, "national_id") + Row(2, fromExcel.User.NationalId) + Row(3, first.User.NationalId) +
                Row(4, blocked.User.NationalId) + Row(5, ineligible.User.NationalId) + Row(6, duplicate.User.NationalId) +
                Row(7, RosterPersianDigits(duplicate.User.NationalId)) + "<row r='8'><c r='A8'><f>1+1</f><v>2</v></c></row>");
            var startUpload = new StartLmsUploadCommand(new(offer.Id, MediaPurpose.OfferingRosterExcel, "roster.xlsx", xlsx.Length));
            Assert.Equal(UploadState.Rejected, (await As(lead.Id, startUpload)).State);
            await Grant(LmsPermissions.TeacherRole, LmsPermissions.RosterImport);
            var ticket = await As(lead.Id, startUpload);
            Assert.Equal(UploadState.Pending, ticket.State);
            using var bytes = new MemoryStream(xlsx);
            var stored = await AsService(lead.Id, sp => sp.GetRequiredService<ILmsFileTransport>().ReceiveAsync(ticket.TrackingId, bytes, xlsx.Length, default));
            await Fails(404, () => AsService(lead.Id, sp => sp.GetRequiredService<ILmsFileTransport>().DownloadAsync(stored.Id, default)));
            var excel = new RosterEnrollmentInput(WorkbookId: stored.Id);
            await Fails(404, () => Preview(platform.Id, excel, "admin"));
            await Fails(404, () => Preview(lead.Id, excel, offering: another.Id));
            var check = await Preview(lead.Id, excel);
            Assert.Equal(new[] { RosterEnrollmentState.Ready, RosterEnrollmentState.AlreadyEnrolled, RosterEnrollmentState.PriorEnrollment,
                RosterEnrollmentState.Rejected, RosterEnrollmentState.Rejected, RosterEnrollmentState.Rejected, RosterEnrollmentState.Rejected },
                check.Rows.Select(r => r.State).ToArray());
            Assert.Null(check.Rows.Single(r => r.Line == 5).StudentName);
            Assert.Equal(3, await db.Set<Enrollment>().CountAsync());
            var applied = await Apply(lead.Id, excel with { Confirmation = check.Confirmation });
            Assert.Equal(2, Assert.Single(applied.Rows.Where(r => r.State == RosterEnrollmentState.Added)).Line);
            var rows = await db.Set<Enrollment>().AsNoTracking().Where(x => x.OfferingId == offer.Id).ToArrayAsync();
            Assert.Equal(4, rows.Length);
            Assert.Equal(EnrollmentStatus.RemovedByAdmin, rows.Single(e => e.Id == removed.Id).Status);
            var added = rows.Single(e => e.StudyRecordId == fromExcel.Study.Id);
            var audit = await db.Set<EnrollmentEvent>().SingleAsync(e => e.EnrollmentId == added.Id);
            Assert.Equal(lead.Id, audit.ActorId);
            Assert.Equal(EnrollmentStatus.Active, audit.Status);
            Assert.Equal("افزودن از اکسلِ ارائه", audit.Reason);
            Assert.Equal(beforeAccounts, await db.Users.CountAsync());
            Assert.Empty(await db.Set<Assessment>().ToArrayAsync());
            clock.Now = term.EnrollClosesUtc;
            await Fails(409, () => Preview(lead.Id, single));
            Assert.False((await As(lead.Id, new GetOfferingQuery(offer.Id, "teacher"))).RosterEnrollmentOpen);
        }
        finally
        {
            try { await db.Database.EnsureDeletedAsync(); }
            finally { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); }
        }
    }

    private static string RosterTestNationalId(int n)
    {
        var firstNine = "007100" + n.ToString("000", CultureInfo.InvariantCulture);
        var remainder = firstNine.Select((digit, i) => (digit - '0') * (10 - i)).Sum() % 11;
        var id = firstNine + (remainder < 2 ? remainder : 11 - remainder).ToString(CultureInfo.InvariantCulture);
        Assert.True(IdentityRules.IsValidNationalId(id));
        return id;
    }
    private static string RosterPersianDigits(string id) => new(id.Select(d => "۰۱۲۳۴۵۶۷۸۹"[d - '0']).ToArray());
}
