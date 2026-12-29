using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ReusableAccess.Application;
using ReusableAccess.Application.Academics;
using ReusableAccess.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Domain.Entities;
using ReusableAccess.Infrastructure.Academics;
using ReusableAccess.Infrastructure.Persistence;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed partial class LmsPersistenceTests
{
    private const string ExamDesignMigration="20261217113000_AddLmsExamDesigner";
    private const string ExamResultsMigration="20261222150000_AddOnlineExamResults";
    [Fact]
    public void NewExamDesignModelAndSnapshotAgree()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>();

        options.UseSqlServer(
            "Server=localhost;Database=ModelOnly;Integrated Security=True;");
        options.UseOpenIddict<Guid>();

        using var db = new ApplicationDbContext(options.Options);
        Assert.Contains(ExamDesignMigration,db.Database.GetMigrations());
        Assert.Contains(ExamResultsMigration,db.Database.GetMigrations());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [AcademicSqlFact]
    public Task ExamDesignAndResultsUpgradePreservesLegacyGrantFromMediaBaseline()=>WithDatabase(async db=>
    {
        var migration=db.GetService<IMigrator>();
        await migration.MigrateAsync("20261211160000_AddStudyMediaAndDiscussion");
        var user=User();
        var faculty = new Faculty { Active = true, Code = "MIG-EX", Title = "آزمایشی" };
        db.AddRange(user, faculty);
        await db.SaveChangesAsync();
        await migration.MigrateAsync("20261217100000_AddExamBankFoundation");
        var grantId = Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO lms.ExamStaffGrant (Id, UserId, FacultyId, Role, Active) VALUES ({grantId}, {user.Id}, {faculty.Id}, 1, 1)");
        await migration.MigrateAsync(ExamResultsMigration);
        Assert.Contains(ExamResultsMigration,await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal(1, await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM lms.ExamStaffGrant WHERE Id = {grantId}").SingleAsync());
        Assert.Contains(ExamDesignMigration,await db.Database.GetAppliedMigrationsAsync());
        Assert.True(await db.Users.AnyAsync(x=>x.Id==user.Id));
        Assert.Empty(await db.Set<ExamDesignDraft>().ToArrayAsync());
        Assert.Empty(await db.Set<ExamDesignBankItem>().ToArrayAsync());
        Assert.Empty(await db.Set<ExamDesignGrant>().ToArrayAsync());
        Assert.Empty(await db.Set<ExamDesignAttempt>().ToArrayAsync());
    });

    [Fact]
    public void OnlineReleaseValidatesRealFourChoicesAndUsesServerBoundaries()
    {
        var start = new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
        var q = new ExamDesignQuestion { Options = ["الف", "ب", "ج", "د"], Key = 1, Weight = 2, Penalty = 0.5m };
        var q2 = new ExamDesignQuestion { Options = ["الف", "ب", "ج", "د"], Key = 4 };
        var f = new ExamDesignForm { Mode = ExamDesignMode.Electronic, StartsUtc = start, LastStartUtc = start.AddMinutes(15),
            EndsUtc = start.AddMinutes(30), Minutes = 20, Items = [q,q2] };
        ExamDesignRules.ReadyOnlinePublication(f);
        Assert.Equal(start.AddMinutes(30), ExamDesignRules.ResultsClose(f));
        f.Timing = ExamDesignTiming.FullFromStart;
        Assert.Equal(start.AddMinutes(35), ExamDesignRules.ResultsClose(f));
        Assert.Equal(13.33m, ExamDesignRules.ResultScore(f,[1,4],[1,null]));
        Assert.Equal(3.33m, ExamDesignRules.ResultScore(f,[1,4],[2,4]));
        Assert.Equal(0m, ExamDesignRules.ResultScore(f,[1,4],[2,null]));
        Assert.True(ExamDesignRules.AppealOpen(start,start.AddHours(72).AddTicks(-1)));
        Assert.False(ExamDesignRules.AppealOpen(start,start.AddHours(72)));
        q.Options = ["الف", "ب", null, "د"];
        Assert.Throws<UseCaseException>(() => ExamDesignRules.ReadyOnlinePublication(f));
        q.Options = ["الف", "ب", "ج", "د", "ه"];
        Assert.Throws<UseCaseException>(() => ExamDesignRules.ReadyOnlinePublication(f));
        q.Options = ["الف", "ب", "ج", "د"];
        f.LastStartUtc = start;
        Assert.Throws<UseCaseException>(() => ExamDesignRules.ReadyOnlinePublication(f));
    }

    [Fact]
    public void ExamWordGroupsNamedScenarioAndKeepsAQuestionNumberButSkipsPlaceholders()
    {
        var one=Q(10,"سناریو یک","متن سناریو");var two=Q(20,"سناریو یک","");var three=Q(21,"سناریو یک","متن سناریو");var four=Q(22,"","");
        var r=ExamDesignOfficeFiles.Import(Doc(one,two,three,four,Q(23,"","",true)),default);
        Assert.Equal(1,r.Skipped);Assert.Equal(4,r.Items.Length);Assert.Equal(20,r.Items[1].OriginalNumber!.Value);
        Assert.All(r.Items.Take(3),q=>Assert.Equal("متن سناریو",q.Scenario));Assert.Null(r.Items[3].ScenarioTitle);Assert.Equal(2,r.Items[1].Key!.Value);
        Assert.Throws<UseCaseException>(()=>ExamDesignOfficeFiles.Import(Doc(one,Q(20,"سناریو یک","متفاوت")),default));
        var unresolved=ExamDesignOfficeFiles.Import(Doc(Q(1,"نام قدیمی","")),default);
        Assert.Equal("نام قدیمی",Assert.Single(unresolved.UnresolvedTitles));Assert.Null(unresolved.Items[0].ScenarioTitle);
    }

    [Fact]
    public void ExamDesignerRoundTripFromEmptyTemplateKeepsSharedContextAndKey()
    {
        var form=ExamDesignOfficeFiles.Import(Doc(Q(1,"زمینه","متن مشترک"),Q(2,"زمینه","")),default);
        var output=ExamDesignOfficeFiles.Export(Doc(Q(1,"","",true),Q(2,"","",true)),form.Items,default);
        var again=ExamDesignOfficeFiles.Import(output,default);
        Assert.Equal(2,again.Items.Length);Assert.Equal(0,again.Skipped);
        Assert.Equal(form.Items[1].Scenario,again.Items[1].Scenario);Assert.Equal(form.Items[0].Key,again.Items[0].Key);
    }

    [Fact]
    public void CenterFourChoiceKeepsGridAndDecorationsAndRoundTripsDocumentNumbering()
    {
        var fakeTemplate=Doc(Q(1,"","",true),Q(2,"","",true));
        var model=ExamDesignOfficeFiles.Import(Doc(Q(10,"سناریوی یک","متن مشترک"),Q(20,"سناریوی یک",""),
            Q(32,"عنوان درس",""),Q(41,"","",true)),default);
        Assert.Equal(41,Assert.Single(model.SkippedNumbers));
        Assert.Equal("عنوان درس",model.Items[2].WordLabel);Assert.Null(model.Items[2].ScenarioTitle);
        var items=model.Items.Reverse().ToArray(); // Old numbering can never become the exported key index.
        var output=ExamDesignOfficeFiles.Export(fakeTemplate,items,default,strictFour:true);
        var again=ExamDesignOfficeFiles.Import(output,default);
        Assert.Equal(new int?[]{1,2,3},again.Items.Select(q=>q.OriginalNumber).ToArray());
        Assert.Equal(new int?[]{32,20,10},items.Select(q=>q.OriginalNumber).ToArray());
        Assert.Equal("عنوان درس",again.Items[0].WordLabel);
        Assert.Equal("متن مشترک",again.Items[1].Scenario);Assert.Equal("متن مشترک",again.Items[2].Scenario);
        Assert.All(again.Items,q=>Assert.Equal(2,q.Key!.Value));
        XNamespace w="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        static XElement ReadBody(byte[] bytes,XNamespace w)
        {
            using var z=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read);
            using var stream=z.GetEntry("word/document.xml")!.Open();
            return XDocument.Load(stream).Root!.Element(w+"body")!;
        }
        var first=ReadBody(fakeTemplate,w).Elements(w+"tbl").First();
        var entries=ReadBody(output,w).Elements().ToArray();
        var tables=entries.Where(e=>e.Name==w+"tbl").ToArray();
        Assert.Equal(3,tables.Length);
        foreach(var t in tables)
        {
            Assert.True(XNode.DeepEquals(first.Element(w+"tblPr"),t.Element(w+"tblPr")));
            Assert.True(XNode.DeepEquals(first.Element(w+"tblGrid"),t.Element(w+"tblGrid")));
            var baseline=first.Elements(w+"tr").ToArray(); var rows=t.Elements(w+"tr").ToArray();
            Assert.Equal(10,rows.Length);
            for(int i=0;i<rows.Length;i++)
            {
                var oldCells=baseline[i].Elements(w+"tc").ToArray();var newCells=rows[i].Elements(w+"tc").ToArray();
                Assert.Equal(oldCells.Length,newCells.Length);
                for(int j=0;j<oldCells.Length;j++)Assert.True(XNode.DeepEquals(oldCells[j].Element(w+"tcPr"),newCells[j].Element(w+"tcPr")));
            }
            Assert.True(XNode.DeepEquals(baseline[2].Elements(w+"tc").ElementAt(2),rows[2].Elements(w+"tc").ElementAt(2)));
        }
        for(int i=1;i<tables.Length;i++)Assert.Contains(entries[(Array.IndexOf(entries,tables[i-1])+1)..Array.IndexOf(entries,tables[i])],e=>e.Name==w+"p" && !e.Descendants(w+"t").Any());
        items[0].Options=["الف","ب","ج","د","ه"];
        Assert.Throws<UseCaseException>(()=>ExamDesignOfficeFiles.Export(fakeTemplate,items,default,strictFour:true));
        items[0].Options=["الف","ب","ج",null];
        Assert.Throws<UseCaseException>(()=>ExamDesignOfficeFiles.Export(fakeTemplate,items,default,strictFour:true));
        Assert.Throws<UseCaseException>(()=>ExamDesignOfficeFiles.Export(Doc(Q(1,"درس","")),again.Items,default,strictFour:true));
    }

    [Fact]
    public void CenterFourChoiceSeparatesDraftValidationFromSubmissionAndKeepsLegacyReadable()
    {
        var q=new ExamDesignQuestion {Id=Guid.NewGuid(),Stem="تنه",Options=["a","b","c",null],Key=2};
        var form=new ExamDesignForm {Id=Guid.NewGuid(),Title="آزمون",Mode=ExamDesignMode.Center,Items=[q],CenterPaperVersion=ExamDesignCenterPaper.FourChoice};
        ExamDesignRules.Validate(form);
        Assert.Throws<UseCaseException>(()=>ExamDesignRules.ReadyCenterPaper(form));
        q.Options[3]="d";
        Assert.Throws<UseCaseException>(()=>ExamDesignRules.ReadyCenterPaper(form));
        q.Points=1.25m;form.TargetPoints=1.20m;
        Assert.Throws<UseCaseException>(()=>ExamDesignRules.ReadyCenterPaper(form));
        form.TargetPoints=1.25m;ExamDesignRules.ReadyCenterPaper(form);
        q.Points=1.234m;Assert.Throws<UseCaseException>(()=>ExamDesignRules.Validate(form));
        form.CenterPaperVersion=0;q.Points=null;q.Options[3]=null;ExamDesignRules.ReadyCenterPaper(form);
    }

    [Fact]
    public void ExamDesignerDistinguishesLateStartRulesAndDoesNotLeakKeyIntoPrintableDto()
    {
        var start=new DateTimeOffset(2026,12,17,9,0,0,TimeSpan.Zero);
        var f=new ExamDesignForm{StartsUtc=start,EndsUtc=start.AddHours(1),LastStartUtc=start.AddHours(1),Minutes=45,Mode=ExamDesignMode.Electronic};
        ExamDesignRules.Ready(f);
        Assert.Equal(start.AddHours(1),ExamDesignRules.Deadline(f,start.AddMinutes(55)));
        f.Timing=ExamDesignTiming.FullFromStart;Assert.Equal(start.AddMinutes(100),ExamDesignRules.Deadline(f,start.AddMinutes(55)));
        var q=new ExamDesignQuestion{Stem="تنه",Options=["اول","دوم","سوم","چهارم"],Key=2,Rationale="PRIVATE_ANSWER_RATIONALE",TeacherEvidence="PRIVATE_TEACHER_EVIDENCE",Level=ExamDesignLevel.Hard};
        var json=JsonSerializer.Serialize(ExamDesignRules.Visible(q,1),ExamDesignRules.Json);
        Assert.DoesNotContain("PRIVATE_",json);Assert.DoesNotContain("\"key\"",json);Assert.DoesNotContain("\"level\"",json);
        Assert.Throws<UseCaseException>(()=>ExamDesignRules.Quotas(new(1,2,3,4),11));
    }

    [Fact]
    public void ExamDesignerComparisonTreatsReorderedChoicesAsSameButNotChangedKey()
    {
        var a=new ExamDesignQuestion{Stem="كدام گزینه؟",Options=["الف","ب","ج","د"],Key=1};
        var b=new ExamDesignQuestion{Stem="کدام گزینه؟",Options=["ب","الف","د","ج"],Key=2};
        var x=new ExamDesignRules.Similar(a);var y=new ExamDesignRules.Similar(b);
        Assert.Equal(1d,ExamDesignRules.Similarity(x,y));Assert.False(ExamDesignRules.Conflict(x,y));
        b.Key=1;Assert.True(ExamDesignRules.Conflict(x,new(b)));
        var provider=new ExamDesignProtection(new EphemeralDataProtectionProvider());var id=Guid.NewGuid();var course=Guid.NewGuid();var owner=Guid.NewGuid();
        var bytes=provider.Pack("bank-key",id,course,owner,new[]{2});
        Assert.Equal(2,provider.Open<int[]>("bank-key",id,course,owner,bytes).Single());
        Assert.Throws<UseCaseException>(()=>provider.Open<int[]>("bank",id,course,owner,bytes));
        Assert.Throws<UseCaseException>(()=>provider.Open<int[]>("bank-key",id,course,Guid.NewGuid(),bytes));
    }

    [AcademicSqlFact]
    public async Task ExamDesignerServerSeparatesBankDraftFacultyAndCenterScopes()
    {
        var services=new ServiceCollection();var clock=new Clock();
        services.AddLogging();services.AddSingleton<TimeProvider>(clock);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        { ["ExamDesign:Enabled"]="true" }).Build());
        services.AddApplication();services.AddInfrastructure(Isolated());services.AddUniversityLms();
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        await using var host=services.BuildServiceProvider(); await using var init=host.CreateAsyncScope();
        var db=init.ServiceProvider.GetRequiredService<ApplicationDbContext>();var api=init.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        async Task<T> As<T>(Guid user,Func<IExamDesign,Task<T>> action)
        {
            api.HttpContext=new DefaultHttpContext { User=new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub",user.ToString())],"fixture")) };
            await using var request=host.CreateAsyncScope();
            try{return await action(request.ServiceProvider.GetRequiredService<IExamDesign>());}
            finally{api.HttpContext=null;}
        }
        try
        {
            await db.Database.MigrateAsync();await host.SeedCompletionCatalogAsync();await host.SeedUniversityLmsAsync();
            var teacher=User();var other=User();var admin=User();admin.IsPlatformSuperAdmin=true;
            var office=User();var center=User();var outsider=User();
            var faculty=new Faculty{Title="دانشکدهٔ آزمایشی",Code="EXA",Active=true};
            var outside=new Faculty{Title="خارج از قلمرو",Code="EXB",Active=true};
            var major=new Major{FacultyId=faculty.Id,Title="رشته",Code="EXAM",Active=true};
            var course=new CatalogCourse{FacultyId=faculty.Id,MajorId=major.Id,Title="درس آزمون",Code="EX-01",Active=true};
            var term=new Term{Year=1405,Season=TermSeason.Mehr,StartsUtc=clock.Now.AddDays(-5),EndsUtc=clock.Now.AddDays(50),
                EnrollOpensUtc=clock.Now.AddDays(-7),EnrollClosesUtc=clock.Now.AddDays(-1),DropOpensUtc=clock.Now.AddDays(-1),DropClosesUtc=clock.Now.AddDays(1),Active=true};
            Offering Group(Guid lead,string code)=>new(){CourseId=course.Id,TermId=term.Id,OwnerMajorId=major.Id,LeadId=lead,GroupCode=code,Audience=OfferingAudience.Specialized,Active=true,PublishedUtc=clock.Now.AddDays(-1)};
            var offer=Group(teacher.Id,"1");var otherOffer=Group(other.Id,"2");
            var secondOffer=Group(teacher.Id,"3");
            db.AddRange(teacher,other,admin,office,center,outsider,faculty,outside,major,course,term,offer,otherOffer,secondOffer,
                new InstructorProfile{Id=teacher.Id,MajorId=major.Id,Active=true},new InstructorProfile{Id=other.Id,MajorId=major.Id,Active=true});
            await db.SaveChangesAsync();db.ChangeTracker.Clear();
            await As(admin.Id,s=>s.Grant(new(office.Id,faculty.Id,ExamDesignRole.Office,true),default));
            await As(admin.Id,s=>s.Grant(new(center.Id,faculty.Id,ExamDesignRole.Center,true),default));
            await As(admin.Id,s=>s.Grant(new(outsider.Id,outside.Id,ExamDesignRole.Center,true),default));
            var form=new ExamDesignForm{Id=Guid.NewGuid(),Title="آزمون خصوصی",ArchiveNote="فصل دوم",Mode=ExamDesignMode.Center,StartsUtc=clock.Now.AddDays(1),Minutes=45,TargetPoints=20m,
                Items=[new(){Id=Guid.NewGuid(),Stem="BANK-CONTENT-ONLY",Options=["الف","ب","ج","د"],Key=2,Level=ExamDesignLevel.Medium,Points=20m}]};
            var saved=await As(teacher.Id,s=>s.Save(offer.Id,form,default));Assert.Equal(1,saved.AddedToBank);
            var draft=await db.Set<ExamDesignDraft>().AsNoTracking().SingleAsync();Assert.True(draft.Answer.Length>1);
            Assert.DoesNotContain("BANK-CONTENT-ONLY",System.Text.Encoding.UTF8.GetString(draft.Body));
            Assert.Empty((await As(other.Id,s=>s.Bank(otherOffer.Id,null,null,null,null,null,1,default))).Rows);
            Assert.Equal(403,(await Assert.ThrowsAsync<UseCaseException>(()=>As(office.Id,s=>s.Get(offer.Id,form.Id,default)))).StatusCode);
            var archived=Assert.Single((await As(teacher.Id,s=>s.Archive(1,"EX-01",default))).Rows);
            Assert.Equal("فصل دوم",archived.Note);
            Assert.Equal("EX-01",archived.CourseCode);
            Assert.Null(archived.LastQuestionRevisionUtc);
            Assert.Empty((await As(other.Id,s=>s.Archive(1,null,default))).Rows);
            var question=form.Items[0].Id;
            var input=new ExamDesignReviseQuestion{ExpectedRevision=saved.Revision!.Value,Title="عنوان اصلاح‌شده",Stem=form.Items[0].Stem,
                Options=form.Items[0].Options,Key=2,Note="اصلاح عنوان"};
            Assert.Equal(404,(await Assert.ThrowsAsync<UseCaseException>(()=>As(other.Id,s=>s.ReviseQuestion(offer.Id,form.Id,question,input,default)))).StatusCode);
            var revised=await As(teacher.Id,s=>s.ReviseQuestion(offer.Id,form.Id,question,input,default));
            Assert.Equal("عنوان اصلاح‌شده",Assert.Single(revised.Form.Items).Title);
            Assert.Equal("اصلاح عنوان",Assert.Single(revised.QuestionRevisions).Note);
            Assert.NotNull(Assert.Single((await As(teacher.Id,s=>s.Archive(1,null,default))).Rows).LastQuestionRevisionUtc);
            Assert.Equal(409,(await Assert.ThrowsAsync<UseCaseException>(()=>As(teacher.Id,s=>s.ReviseQuestion(offer.Id,form.Id,question,input,default)))).StatusCode);
            Assert.Equal(ExamDesignCenterPaper.FourChoice,revised.Form.CenterPaperVersion);
            Assert.Equal(20m,Assert.Single(revised.Form.Items).Points!.Value);
            revised.Form.TargetPoints=19m;
            revised.Form.CenterPaperVersion=0; // A client cannot downgrade a protected draft.
            var unbalanced=await As(teacher.Id,s=>s.Save(offer.Id,revised.Form,default));
            Assert.Equal(400,(await Assert.ThrowsAsync<UseCaseException>(()=>As(teacher.Id,s=>s.Act(offer.Id,form.Id,new(unbalanced.Revision!.Value,"submit"),default)))).StatusCode);
            Assert.Equal(404,(await Assert.ThrowsAsync<UseCaseException>(()=>As(office.Id,s=>s.Case(form.Id,ExamDesignRole.Office,default)))).StatusCode);
            var checkedForm=(await As(teacher.Id,s=>s.Get(offer.Id,form.Id,default))).Form;
            Assert.Equal(ExamDesignCenterPaper.FourChoice,checkedForm.CenterPaperVersion);
            checkedForm.TargetPoints=20m;
            var balanced=await As(teacher.Id,s=>s.Save(offer.Id,checkedForm,default));
            await As(teacher.Id,s=>s.Act(offer.Id,form.Id,new(balanced.Revision!.Value,"submit"),default));
            var submitted=await As(teacher.Id,s=>s.Get(offer.Id,form.Id,default));
            input.ExpectedRevision=submitted.Form.ExpectedRevision!.Value;
            Assert.False(submitted.CanRevise);
            Assert.Equal(409,(await Assert.ThrowsAsync<UseCaseException>(()=>As(teacher.Id,s=>s.ReviseQuestion(offer.Id,form.Id,question,input,default)))).StatusCode);
            Assert.Equal(ExamDesignState.Faculty,submitted.Row.State);
            var staff=await As(office.Id,s=>s.Case(form.Id,ExamDesignRole.Office,default));
            Assert.DoesNotContain("BANK-CONTENT-ONLY",JsonSerializer.Serialize(staff));
            Assert.Equal(404,(await Assert.ThrowsAsync<UseCaseException>(()=>As(center.Id,s=>s.CenterQuestions(form.Id,default)))).StatusCode);
            Assert.Equal(404,(await Assert.ThrowsAsync<UseCaseException>(()=>As(office.Id,s=>s.CenterQuestions(form.Id,default)))).StatusCode);
            Assert.Equal(403,(await Assert.ThrowsAsync<UseCaseException>(()=>As(office.Id,s=>s.Keys(form.Id,ExamDesignRole.Office,default)))).StatusCode);
            Assert.Equal(404,(await Assert.ThrowsAsync<UseCaseException>(()=>As(outsider.Id,s=>s.CenterQuestions(form.Id,default)))).StatusCode);
            var quick=await As(teacher.Id,s=>s.Quick(offer.Id,new(2,new(0,2,0,0),[],null,true),default));
            Assert.Single(quick.Items);Assert.Equal(1,quick.Missing.Medium);
            var written=new ExamDesignForm { Id=Guid.NewGuid(),Mode=ExamDesignMode.Written,Title="آزمون تشریحی",
                Items=[new(){Id=Guid.NewGuid(),Stem="متن سؤال تشریحی",Options=[]}] };
            var writtenSaved=await As(teacher.Id,s=>s.Save(offer.Id,written,default));
            Assert.Equal(0,writtenSaved.AddedToBank);
            var printable=await As(teacher.Id,s=>s.Print(offer.Id,written.Id,default));
            Assert.Empty(Assert.Single(printable.Items).Options);
            var writtenDetail=await As(teacher.Id,s=>s.Get(offer.Id,written.Id,default));
            Assert.Null(Assert.Single(writtenDetail.Form.Items).Key);
            Assert.Equal(409,(await Assert.ThrowsAsync<UseCaseException>(()=>As(teacher.Id,s=>s.Act(offer.Id,written.Id,new(writtenSaved.Revision!.Value,"publish"),default)))).StatusCode);

            var student = User(); var classmate = User();
            var degree = new Degree { Code = "EX-D", Title = "کارشناسی", Active = true };
            var program = new AcademicProgram { MajorId = major.Id, DegreeId = degree.Id, Active = true };
            var cohort = new Cohort { ProgramId = program.Id, Year = 1404, Season = TermSeason.Mehr, Active = true };
            var study = new StudyRecord { StudentId = student.Id, CohortId = cohort.Id, Number = "E-01", OpenedUtc = clock.Now.AddDays(-10) };
            var study2 = new StudyRecord { StudentId = classmate.Id, CohortId = cohort.Id, Number = "E-02", OpenedUtc = clock.Now.AddDays(-10) };
            db.AddRange(student, classmate, degree, program, cohort, study, study2,
                new StudentProfile { Id = student.Id, Active = true }, new StudentProfile { Id = classmate.Id, Active = true },
                new Enrollment { StudyRecordId = study.Id, OfferingId = offer.Id, Status = EnrollmentStatus.Active, CreatedUtc = clock.Now, ChangedUtc = clock.Now },
                new Enrollment { StudyRecordId = study2.Id, OfferingId = offer.Id, Status = EnrollmentStatus.Active, CreatedUtc = clock.Now, ChangedUtc = clock.Now });
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            async Task<ExamDesignForm> Online(bool auto)
            {
                var f = new ExamDesignForm { Id = Guid.NewGuid(), Title = "آزمون آنلاین", Mode = ExamDesignMode.Electronic,
                    StartsUtc = clock.Now.AddMinutes(1), LastStartUtc = clock.Now.AddMinutes(5), EndsUtc = clock.Now.AddMinutes(15),
                    Minutes = 10, AutoPublishResults = auto, Items = [new() { Id = Guid.NewGuid(), Stem = "سؤال آزمون آنلاین", Options = ["یک","دو","سه","چهار"], Key = 1 }] };
                var save = await As(teacher.Id,s=>s.Save(offer.Id,f,default));
                await As(teacher.Id,s=>s.Act(offer.Id,f.Id,new(save.Revision!.Value,"publish"),default));
                return f;
            }
            var online = await Online(false);
            var manualMode = await As(teacher.Id,s=>s.ReleaseStatus(offer.Id,online.Id,default));
            Assert.False(manualMode.Automatic);
            Assert.False(manualMode.CanPublish);
            Assert.True(manualMode.CanSetAutomatic);
            Assert.Equal(404,(await Assert.ThrowsAsync<UseCaseException>(()=>As(teacher.Id,s=>s.SetResultMode(secondOffer.Id,online.Id,new(true),default)))).StatusCode);
            Assert.Equal(400,(await Assert.ThrowsAsync<UseCaseException>(()=>As(teacher.Id,s=>s.SetResultMode(offer.Id,online.Id,new(null),default)))).StatusCode);
            var secondExam = new ExamDesignForm { Id = Guid.NewGuid(), Mode = ExamDesignMode.Written, Title = "آزمون ارائهٔ دوم",
                Items = [new() { Id = Guid.NewGuid(), Stem = "متن سؤال تشریحی", Options = [] }] };
            await As(teacher.Id,s=>s.Save(secondOffer.Id,secondExam,default));

            var offerExams = await As(teacher.Id,s=>s.OfferingExams(offer.Id,1,default));
            Assert.True(offerExams.Enabled);
            Assert.All(offerExams.Rows,row=>Assert.Equal(offer.Id,row.OfferingId));
            var listedOnline = Assert.Single(offerExams.Rows.Where(row=>row.Id==online.Id));
            Assert.True(listedOnline.HasResultCycle);
            Assert.Equal(online.StartsUtc, listedOnline.StartsUtc);
            Assert.Equal(0, listedOnline.ParticipantCount!.Value);
            Assert.Equal(listedOnline.Id,(await As(teacher.Id,s=>s.Get(listedOnline.OfferingId,listedOnline.Id,default))).Row.Id);
            Assert.Contains((await As(teacher.Id,s=>s.Archive(1,null,default))).Rows,row=>row.Exam.Id==online.Id && row.Exam.OfferingId==offer.Id);
            var listedSecond = Assert.Single((await As(teacher.Id,s=>s.OfferingExams(secondOffer.Id,1,default))).Rows);
            Assert.Equal(secondExam.Id,listedSecond.Id);
            Assert.Equal(secondOffer.Id,listedSecond.OfferingId);
            Assert.False(listedSecond.HasResultCycle);
            Assert.Null(listedSecond.ParticipantCount);
            Assert.Equal(403,(await Assert.ThrowsAsync<UseCaseException>(()=>As(other.Id,s=>s.OfferingExams(offer.Id,1,default)))).StatusCode);
            clock.Now = online.StartsUtc!.Value;
            var attempt = await As(student.Id,s=>s.Attempt(offer.Id,online.Id,true,null,default));
            var afterStart = await As(teacher.Id,s=>s.OfferingExams(offer.Id,1,default));
            Assert.Equal(1, afterStart.Rows.Single(row=>row.Id==online.Id).ParticipantCount!.Value);
            var finished = await As(student.Id,s=>s.Attempt(offer.Id,online.Id,false,new(attempt.Revision,1,"finish"),default));
            Assert.True(finished.Done); Assert.False(finished.HasPublishedResult);
            Assert.Equal(404,(await Assert.ThrowsAsync<UseCaseException>(()=>As(student.Id,s=>s.Result(offer.Id,online.Id,default)))).StatusCode);
            Assert.Equal(409,(await Assert.ThrowsAsync<UseCaseException>(()=>As(teacher.Id,s=>s.PublishResults(offer.Id,online.Id,default)))).StatusCode);
            clock.Now = online.EndsUtc!.Value;
            Assert.True(await As(teacher.Id,s=>s.PublishResults(offer.Id,online.Id,default)));
            var result = await As(student.Id,s=>s.Result(offer.Id,online.Id,default));
            Assert.Equal(20m,result.Score); Assert.Equal(1,Assert.Single(result.Answers).Selected!.Value);
            Assert.Equal(404,(await Assert.ThrowsAsync<UseCaseException>(()=>As(classmate.Id,s=>s.Result(offer.Id,online.Id,default)))).StatusCode);
            Assert.Equal(403,(await Assert.ThrowsAsync<UseCaseException>(()=>As(other.Id,s=>s.ReleaseStatus(offer.Id,online.Id,default)))).StatusCode);
            const string appealText = "درخواست بررسی";
            const string replyText = "بررسی شد";
            Assert.NotNull((await As(student.Id,s=>s.Appeal(offer.Id,online.Id,new(appealText),default))).AppealedUtc);
            Assert.True(await As(teacher.Id,s=>s.ReplyToAppeal(offer.Id,online.Id,student.Id,new(replyText),default)));

            var automatic = await Online(true);
            Assert.Equal(409,(await Assert.ThrowsAsync<UseCaseException>(()=>As(teacher.Id,s=>s.SetResultMode(offer.Id,online.Id,new(true),default)))).StatusCode);

            // Reuse the same owning lead and leave Teach in place on the fixture's teacher role.
            var teacherRole = await db.Set<Role>().Include(x => x.Permissions).SingleAsync(x => x.Code == LmsPermissions.TeacherRole);
            var release = await db.Set<Permission>().SingleAsync(p => p.Key == LmsPermissions.Release);
            Assert.True(teacherRole.RemovePermission(release.Id));
            await db.SaveChangesAsync();
            var restricted = await As(teacher.Id,s=>s.ReleaseStatus(offer.Id,online.Id,default));
            Assert.Equal(result.PublishedUtc, restricted.PublishedUtc!.Value);
            Assert.False(restricted.CanPublish);
            Assert.False(restricted.CanReply);
            Assert.False(restricted.CanSetAutomatic);
            Assert.False((await As(teacher.Id,s=>s.ReleaseStatus(offer.Id,automatic.Id,default))).CanSetAutomatic);
            Assert.Equal(403,(await Assert.ThrowsAsync<UseCaseException>(()=>As(teacher.Id,s=>s.SetResultMode(offer.Id,automatic.Id,new(false),default)))).StatusCode);
            Assert.Equal(403,(await Assert.ThrowsAsync<UseCaseException>(()=>Online(true))).StatusCode);
            Assert.Empty(restricted.Appeals);
            var ownResult = await As(student.Id,s=>s.Result(offer.Id,online.Id,default));
            Assert.Equal(appealText, ownResult.AppealText);
            Assert.Equal(replyText, ownResult.AppealReply);

            Assert.True(teacherRole.AddPermission(release));
            await db.SaveChangesAsync();
            var allowed = await As(teacher.Id,s=>s.ReleaseStatus(offer.Id,online.Id,default));
            Assert.True(allowed.CanReply);
            Assert.Equal(new ExamDesignAppealRow(student.Id, student.DisplayName, appealText, ownResult.AppealedUtc!.Value,
                replyText, ownResult.AppealAnsweredUtc), Assert.Single(allowed.Appeals));
            Assert.False(allowed.CanSetAutomatic);
            Assert.True((await As(teacher.Id,s=>s.ReleaseStatus(offer.Id,automatic.Id,default))).Automatic);
            clock.Now = automatic.StartsUtc!.Value;
            await As(student.Id,s=>s.Attempt(offer.Id,automatic.Id,true,null,default));
            async Task<bool> RunAuto()
            {
                await using var job = host.CreateAsyncScope();
                return await job.ServiceProvider.GetRequiredService<LmsExamDesign>().AutoRelease(automatic.Id,default);
            }
            Assert.False(await RunAuto());
            clock.Now = automatic.EndsUtc!.Value;
            Assert.True(await As(teacher.Id,s=>s.SetResultMode(offer.Id,automatic.Id,new(false),default)));
            Assert.False(await RunAuto());
            var due = await As(teacher.Id,s=>s.ReleaseStatus(offer.Id,automatic.Id,default));
            Assert.False(due.Automatic);
            Assert.True(due.CanPublish);
            Assert.Null(due.PublishedUtc);
            Assert.Equal(404,(await Assert.ThrowsAsync<UseCaseException>(()=>As(student.Id,s=>s.Result(offer.Id,automatic.Id,default)))).StatusCode);
            Assert.True(await As(teacher.Id,s=>s.SetResultMode(offer.Id,automatic.Id,new(true),default)));
            Assert.True(await RunAuto()); Assert.False(await RunAuto());
            Assert.Equal(409,(await Assert.ThrowsAsync<UseCaseException>(()=>As(teacher.Id,s=>s.SetResultMode(offer.Id,automatic.Id,new(false),default)))).StatusCode);
            var autoResult = await As(student.Id,s=>s.Result(offer.Id,automatic.Id,default));
            Assert.Equal(0m,autoResult.Score);
            clock.Now = autoResult.AppealDeadlineUtc;
            Assert.Equal(409,(await Assert.ThrowsAsync<UseCaseException>(()=>As(student.Id,s=>s.Appeal(offer.Id,automatic.Id,new("دیرهنگام"),default)))).StatusCode);
        }
        finally{await db.Database.EnsureDeletedAsync();}
    }

    private static string Q(int n,string title,string context,bool empty=false)
    {
        static string C(string s,int span)=>$"<w:tc><w:tcPr><w:gridSpan w:val=\"{span}\"/></w:tcPr><w:p><w:r><w:t>{s}</w:t></w:r></w:p></w:tc>";
        static string Row(params string[] s)
        {
            int[] spans=s.Length switch{1=>[5],2=>[1,4],3=>[1,1,3],_=>[1,2,1,1]};
            return "<w:tr>"+string.Concat(s.Select((text,i)=>C(text,spans[i])))+"</w:tr>";
        }
        const string guide="ردیف راهنما";
        return "<w:tbl><w:tblPr><w:bidiVisual/></w:tblPr><w:tblGrid>"+string.Concat(Enumerable.Repeat("<w:gridCol w:w=\"500\"/>",5))+"</w:tblGrid>"+
            Row(guide)+Row(context)+Row("",title,"زمان سؤال","")+
            Row(n.ToString(),empty?"محل درج متن یا تنه سوال":"تنهٔ آزمایشی")+
            Row("","1",empty?"محل درج گزینه اول":"الف")+Row(empty?"":"*","2",empty?"محل درج گزینه دوم":"ب")+
            Row("","3",empty?"محل درج گزینه سوم":"ج")+Row("","4",empty?"محل درج گزینه چهارم":"د")+
            Row("منبع","")+Row("توضیح","")+"</w:tbl>";
    }
    private static byte[] Doc(params string[] ts)
    {
        using var ms=new MemoryStream();
        using(var z=new ZipArchive(ms,ZipArchiveMode.Create,true))
        {
            Part("[Content_Types].xml","""<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>""");
            Part("word/document.xml","""<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body><w:p/>"""+string.Join("<w:p/>",ts)+"<w:sectPr/></w:body></w:document>");
            void Part(string key,string text){using var w=new StreamWriter(z.CreateEntry(key).Open());w.Write(text);}
        }
        return ms.ToArray();
    }
}
