using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ReusableAccess.Application;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure;
using ReusableAccess.Infrastructure.Academics;
using ReusableAccess.Infrastructure.Persistence;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed partial class LmsPersistenceTests
{
    [AcademicSqlFact]
    public async Task Duplicate_course_code_is_a_result_and_the_same_code_is_allowed_in_another_major()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(Isolated());
        services.AddUniversityLms();
        await using var host = services.BuildServiceProvider();
        await using var scope = host.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var http = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();

        try
        {
            await db.Database.MigrateAsync();
            var admin = User();
            admin.IsPlatformSuperAdmin = true;
            var faculty = new Faculty { Code = "CATALOG", Title = "آموزش", Active = true };
            var a = new Major { Code = "MA", Title = "رشتهٔ اول", FacultyId = faculty.Id, Active = true };
            var b = new Major { Code = "MB", Title = "رشتهٔ دوم", FacultyId = faculty.Id, Active = true };
            db.AddRange(admin, faculty, a, b);
            await db.SaveChangesAsync();

            async Task<CatalogSaveResult> Save(Guid major, string code, string title, Guid? id = null)
            {
                http.HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", admin.Id.ToString())], "test"))
                };
                await using var request = host.CreateAsyncScope();
                try
                {
                    return await request.ServiceProvider.GetRequiredService<ISender>().Send(
                        new SaveCatalogCommand("courses", new CatalogEdit(id, major, null, code, title)));
                }
                finally { http.HttpContext = null; }
            }

            var first = await Save(a.Id, "CL-101", "درس اول");
            Assert.NotNull(first.Id);
            var duplicate = await Save(a.Id, " cl-101 ", "نباید ثبت شود");
            Assert.Equal(CatalogSaveResult.DuplicateCourseCode, duplicate);
            Assert.Equal(first.Id, (await Save(a.Id, "CL-101", "عنوان جایگزین", first.Id)).Id);
            Assert.NotNull((await Save(b.Id, "CL-101", "همان کد در رشتهٔ دیگر")).Id);

            var rows = await db.Set<CatalogCourse>().AsNoTracking().Where(x => x.Code == "CL-101").ToArrayAsync();
            Assert.Equal(2, rows.Length);
            Assert.Equal("عنوان جایگزین", Assert.Single(rows.Where(x => x.MajorId == a.Id)).Title);
            Assert.Single(rows.Where(x => x.MajorId == b.Id));
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
