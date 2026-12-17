using System.IO.Compression;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Hums.ExamBank;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using ReusableAccess.Application;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure;
using ReusableAccess.Infrastructure.Academics;
using ReusableAccess.Infrastructure.Persistence;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed partial class LmsPersistenceTests
{
    private const string ExamMigration = "20261217100000_AddExamBankFoundation";

    [Fact]
    public void ExamWordProfileUsesStarCellAndBlocksMissingSeparators()
    {
        var data = ExamFixture();
        var parsed = ExamWordReader.Inspect(data,default);
        Assert.True(parsed.Preview.CanCommit);
        Assert.Equal(1,parsed.Preview.Placeholders);
        Assert.Equal(2,Assert.Single(parsed.Questions).CorrectOption);
        Assert.Equal("گزینه * یک",parsed.Questions[0].Options[0]);
        Assert.False(ExamWordReader.Inspect(ExamFixture(gap:false),default).Preview.CanCommit);
        Assert.False(ExamWordReader.Inspect(ExamFixture(doubleStar:true),default).Preview.CanCommit);
    }

    [Fact]
    public void ExamCiphertextIsBoundButOrganizationalRolesCannotOpenBank()
    {
        var id = Guid.NewGuid(); var owner = new BankOwner(Guid.NewGuid(),Guid.NewGuid());
        var faculty = Guid.NewGuid(); var version = Guid.NewGuid();
        var teacher = new Actor(owner.TeacherId,true,true,new HashSet<Guid> {owner.CourseId},[]);
        var office = new Actor(Guid.NewGuid(),true,false,new HashSet<Guid>(),[new(ExamRole.FacultyExamOffice,faculty)]);
        var center = office with { ActiveGrants = [new(ExamRole.ExamCenter,faculty)] };
        var exam = new ExamScope(Guid.NewGuid(),Guid.NewGuid(),owner,faculty,version,ExamStage.Finalized,version,true);
        Assert.True(ExamAccess.CanReadOfficeKey(office,exam));
        Assert.False(ExamAccess.CanReadOfficeKey(office,exam with { FacultyId = Guid.NewGuid() }));
        Assert.False(ExamAccess.CanReadOfficeKey(office,exam with { QuestionVersionId = Guid.NewGuid() }));
        Assert.False(ExamAccess.CanReadCenterVersion(office,exam));
        Assert.True(ExamAccess.CanExportCenterWord(center,exam));
        Assert.False(ExamAccess.CanReadCenterVersion(center,exam with { RoutedToCenter = false }));
        var crypto = new BankProtection(new EphemeralDataProtectionProvider());
        var sealedItem = crypto.Seal(teacher,owner,id,new("question confidential",["yes","no",null,null]),1,Difficulty.Medium);
        Assert.Equal("question confidential",crypto.Open(teacher,sealedItem).Content.Stem);
        Assert.Throws<UnauthorizedAccessException>(() => { _ = crypto.Open(office,sealedItem); });
        Assert.Throws<CryptographicException>(() => { _ = crypto.Open(teacher,sealedItem with { ItemId = Guid.NewGuid() }); });
        Assert.Throws<CryptographicException>(() => { _ = crypto.Open(teacher,sealedItem with { Answer = sealedItem.Body }); });
    }

    [AcademicSqlFact]
    public async Task ExamMigrationAndSqlRoundTripEnforceOwnerAndGrantBoundaries()
    {
        var cs = Isolated(); var clock = new Clock();
        var services = new ServiceCollection();
        services.AddLogging(); services.AddSingleton<TimeProvider>(clock);
        services.AddApplication(); services.AddInfrastructure(cs); services.AddUniversityLms();
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        await using var host = services.BuildServiceProvider();
        await using var setup = host.CreateAsyncScope();
        var db = setup.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var http = setup.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        async Task<T> As<T>(Guid id,Func<ILmsExamBank,Task<T>> action)
        {
            http.HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub",id.ToString())],"test")) };
            await using var scope = host.CreateAsyncScope();
            try { return await action(scope.ServiceProvider.GetRequiredService<ILmsExamBank>()); }
            finally { http.HttpContext = null; }
        }
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261211160000_AddStudyMediaAndDiscussion");
            var teacher = User(); var otherTeacher = User(); var office = User(); var student = User(); var admin = User(); admin.IsPlatformSuperAdmin = true;
            db.AddRange(teacher,otherTeacher,office,student,admin);
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            await migrator.MigrateAsync(ExamMigration);
            Assert.Contains(ExamMigration,await db.Database.GetAppliedMigrationsAsync());
            Assert.True(await db.Users.AnyAsync(x => x.Id == teacher.Id));
            Assert.False(await db.Set<ExamStaffGrant>().AnyAsync());
            await host.SeedCompletionCatalogAsync(); await host.SeedUniversityLmsAsync();

            var faculty = new Faculty { Code = "EX", Title = "Exam", Active = true };
            var major = new Major { FacultyId = faculty.Id, Code = "EX-M", Title = "Exam major", Active = true };
            var course = new CatalogCourse { FacultyId = faculty.Id, MajorId = major.Id, Code = "EX-1", Title = "درس", Active = true };
            var unrelated = new CatalogCourse { FacultyId = faculty.Id, MajorId = major.Id, Code = "EX-2", Title = "درس دیگر", Active = true };
            var term = new Term { Year = 1405, Season = TermSeason.Mehr, StartsUtc = clock.Now.AddDays(-2), EndsUtc = clock.Now.AddDays(15),
                EnrollOpensUtc = clock.Now.AddDays(-3), EnrollClosesUtc = clock.Now.AddDays(-1), DropOpensUtc = clock.Now.AddDays(-1), DropClosesUtc = clock.Now, Active = true };
            db.AddRange(faculty,major,course,unrelated,term,
                new InstructorProfile { Id = teacher.Id, MajorId = major.Id, Active = true },
                new InstructorProfile { Id = otherTeacher.Id, MajorId = major.Id, Active = true },
                new Offering { CourseId = course.Id, LeadId = teacher.Id, TermId = term.Id, GroupCode = "1", Active = true, Audience = OfferingAudience.Specialized, OwnerMajorId = major.Id },
                new Offering { CourseId = course.Id, LeadId = otherTeacher.Id, TermId = term.Id, GroupCode = "2", Active = true, Audience = OfferingAudience.Specialized, OwnerMajorId = major.Id });
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            await As(admin.Id,s => s.SetStaffGrant(new(office.Id,faculty.Id,ExamStaffRole.FacultyExamOffice,true),default));
            Assert.Single(await As(office.Id,s => s.OwnStaffScopes(default)));
            Assert.Equal(403,(await Assert.ThrowsAsync<UseCaseException>(() => As(office.Id,s => s.StaffGrants(faculty.Id,default)))).StatusCode);
            var input = new ExamQuestionEdit { Stem = "CONFIDENTIAL_MARKER_91", Options = ["الف","ب","ج","د"], CorrectOption = 3, Difficulty = ExamDifficulty.Hard };
            var id = await As(teacher.Id,s => s.Create(course.Id,input,default));
            var raw = await db.Set<ExamBankQuestion>().AsNoTracking().SingleAsync(x => x.Id == id);
            Assert.DoesNotContain(input.Stem,Encoding.UTF8.GetString(raw.ProtectedBody));
            Assert.True(raw.ProtectedAnswer.Length > 1);
            Assert.Equal(3,(await As(teacher.Id,s => s.Read(course.Id,id,default))).CorrectOption);
            Assert.Equal(404,(await Assert.ThrowsAsync<UseCaseException>(() => As(otherTeacher.Id,s => s.Read(course.Id,id,default)))).StatusCode);
            Assert.Equal(404,(await Assert.ThrowsAsync<UseCaseException>(() => As(teacher.Id,s => s.Read(unrelated.Id,id,default)))).StatusCode);
            Assert.Equal(403,(await Assert.ThrowsAsync<UseCaseException>(() => As(student.Id,s => s.Read(course.Id,id,default)))).StatusCode);
            Assert.Equal(403,(await Assert.ThrowsAsync<UseCaseException>(() => As(office.Id,s => s.Read(course.Id,id,default)))).StatusCode);
            Assert.Equal(403,(await Assert.ThrowsAsync<UseCaseException>(() => As(admin.Id,s => s.Read(course.Id,id,default)))).StatusCode);
            var word = new ExamWordInput { File = ExamFixture() };
            var preview = await As(teacher.Id,s => s.PreviewWord(course.Id,word,default));
            Assert.Equal(1,await db.Set<ExamBankQuestion>().CountAsync());
            word.PreviewHash = preview.Hash;
            Assert.Equal(1,await As(teacher.Id,s => s.CommitWord(course.Id,word,default)));
            var first = (await As(teacher.Id,s => s.List(course.Id,1,default))).Items[0];
            await As(teacher.Id,s => s.Move(course.Id,id,new(first.Revision,1),default));
            input.ExpectedRevision = first.Revision;
            Assert.Equal(409,(await Assert.ThrowsAsync<UseCaseException>(() => As(teacher.Id,s => s.Update(course.Id,id,input,default)))).StatusCode);
            await As(admin.Id,s => s.SetStaffGrant(new(office.Id,faculty.Id,ExamStaffRole.FacultyExamOffice,false),default));
            Assert.Empty(await As(office.Id,s => s.OwnStaffScopes(default)));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static byte[] ExamFixture(bool gap = true, bool doubleStar = false)
    {
        string Cell(int span,string s) => $"<w:tc><w:tcPr><w:gridSpan w:val=\"{span}\"/></w:tcPr><w:p><w:r><w:t>{s}</w:t></w:r></w:p></w:tc>";
        string Row(params string[] cells) => "<w:tr>" + string.Concat(cells) + "</w:tr>";
        string Table(int number,bool blank) => "<w:tbl><w:tblPr><w:bidiVisual/></w:tblPr>" +
            Row(Cell(5,"متن سناریو برای سوالات"))+Row(Cell(5,""))+Row(Cell(1,""),Cell(2,"محل درج نام درس یا آزمون"),Cell(1,"زمان سوال"),Cell(1,""))+
            Row(Cell(1,number.ToString()),Cell(4,blank ? "محل درج متن یا تنه سوال" : "تنهٔ آزمایشی"))+
            Row(Cell(1,!blank && doubleStar ? "*" : ""),Cell(1,"1"),Cell(3,blank ? "" : "گزینه * یک"))+
            Row(Cell(1,blank ? "" : "*"),Cell(1,"2"),Cell(3,blank ? "" : "گزینه دو"))+
            Row(Cell(1,""),Cell(1,"3"),Cell(3,""))+Row(Cell(1,""),Cell(1,"4"),Cell(3,""))+
            Row(Cell(1,"منبع:"),Cell(4,""))+Row(Cell(1,"توضیح:"),Cell(4,""))+"</w:tbl>";
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes,ZipArchiveMode.Create,true))
        {
            Part("[Content_Types].xml","<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>");
            Part("word/document.xml","<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>"+Table(1,false)+(gap?"<w:p/>":"")+Table(2,true)+"</w:body></w:document>");
            void Part(string name,string value) { using var stream = new StreamWriter(zip.CreateEntry(name).Open()); stream.Write(value); }
        }
        return bytes.ToArray();
    }
}
