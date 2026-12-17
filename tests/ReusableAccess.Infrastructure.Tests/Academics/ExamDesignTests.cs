using System.IO.Compression;
using System.Text.Json;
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
using ReusableAccess.Infrastructure.Academics;
using ReusableAccess.Infrastructure.Persistence;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed partial class LmsPersistenceTests
{
    private const string ExamDesignMigration="20261217113000_AddLmsExamDesigner";
    [Fact]
    public void NewExamDesignModelAndSnapshotAgree()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>();

        options.UseSqlServer(
            "Server=localhost;Database=ModelOnly;Integrated Security=True;");
        options.UseOpenIddict<Guid>();

        using var db = new ApplicationDbContext(options.Options);
        Assert.Contains(ExamDesignMigration,db.Database.GetMigrations());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [AcademicSqlFact]
    public Task ExamDesignerCreatesOnlyNewTablesFromMediaBaseline()=>WithDatabase(async db=>
    {
        var migration=db.GetService<IMigrator>();
        await migration.MigrateAsync("20261211160000_AddStudyMediaAndDiscussion");
        var user=User();db.Users.Add(user);await db.SaveChangesAsync();
        await migration.MigrateAsync(ExamDesignMigration);
        Assert.Contains(ExamDesignMigration,await db.Database.GetAppliedMigrationsAsync());
        Assert.True(await db.Users.AnyAsync(x=>x.Id==user.Id));
        Assert.Empty(await db.Set<ExamDesignDraft>().ToArrayAsync());
        Assert.Empty(await db.Set<ExamDesignBankItem>().ToArrayAsync());
        Assert.Empty(await db.Set<ExamDesignGrant>().ToArrayAsync());
        Assert.Empty(await db.Set<ExamDesignAttempt>().ToArrayAsync());
    });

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
            db.AddRange(teacher,other,admin,office,center,outsider,faculty,outside,major,course,term,offer,otherOffer,
                new InstructorProfile{Id=teacher.Id,MajorId=major.Id,Active=true},new InstructorProfile{Id=other.Id,MajorId=major.Id,Active=true});
            await db.SaveChangesAsync();db.ChangeTracker.Clear();
            await As(admin.Id,s=>s.Grant(new(office.Id,faculty.Id,ExamDesignRole.Office,true),default));
            await As(admin.Id,s=>s.Grant(new(center.Id,faculty.Id,ExamDesignRole.Center,true),default));
            await As(admin.Id,s=>s.Grant(new(outsider.Id,outside.Id,ExamDesignRole.Center,true),default));
            var form=new ExamDesignForm{Id=Guid.NewGuid(),Title="آزمون خصوصی",Mode=ExamDesignMode.Center,StartsUtc=clock.Now.AddDays(1),Minutes=45,
                Items=[new(){Id=Guid.NewGuid(),Stem="BANK-CONTENT-ONLY",Options=["الف","ب","ج","د"],Key=2,Level=ExamDesignLevel.Medium}]};
            var saved=await As(teacher.Id,s=>s.Save(offer.Id,form,default));Assert.Equal(1,saved.AddedToBank);
            var draft=await db.Set<ExamDesignDraft>().AsNoTracking().SingleAsync();Assert.True(draft.Answer.Length>1);
            Assert.DoesNotContain("BANK-CONTENT-ONLY",System.Text.Encoding.UTF8.GetString(draft.Body));
            Assert.Empty((await As(other.Id,s=>s.Bank(otherOffer.Id,null,null,null,null,null,1,default))).Rows);
            Assert.Equal(403,(await Assert.ThrowsAsync<UseCaseException>(()=>As(office.Id,s=>s.Get(offer.Id,form.Id,default)))).StatusCode);
            await As(teacher.Id,s=>s.Act(offer.Id,form.Id,new(saved.Revision!.Value,"submit"),default));
            var staff=await As(office.Id,s=>s.Case(form.Id,ExamDesignRole.Office,default));
            Assert.DoesNotContain("BANK-CONTENT-ONLY",JsonSerializer.Serialize(staff));
            Assert.Equal(403,(await Assert.ThrowsAsync<UseCaseException>(()=>As(office.Id,s=>s.Keys(form.Id,ExamDesignRole.Office,default)))).StatusCode);
            Assert.Equal(404,(await Assert.ThrowsAsync<UseCaseException>(()=>As(outsider.Id,s=>s.CenterQuestions(form.Id,default)))).StatusCode);
            var quick=await As(teacher.Id,s=>s.Quick(offer.Id,new(2,new(0,2,0,0),[],null,true),default));
            Assert.Single(quick.Items);Assert.Equal(1,quick.Missing.Medium);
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
        return "<w:tbl><w:tblPr><w:bidiVisual/></w:tblPr>"+Row(guide)+Row(context)+Row("",title,"زمان سؤال","")+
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
