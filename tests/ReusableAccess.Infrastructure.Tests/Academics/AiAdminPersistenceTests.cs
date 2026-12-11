using System.Security.Claims;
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
    public async Task AiSettingsAreAdminOnlyEncryptedAndRevisionProtected()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(TimeProvider.System);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<IDataProtectionProvider, EphemeralDataProtectionProvider>();
        services.AddSingleton<IHostEnvironment>(new LearningTestEnvironment());
        services.AddApplication(); services.AddInfrastructure(Isolated()); services.AddUniversityLms();
        await using var host = services.BuildServiceProvider();
        await using var scope = host.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var http = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        async Task<T> As<T>(Guid user, Func<IAiAdmin, Task<T>> action)
        {
            http.HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", user.ToString())], "test")) };
            await using var request = host.CreateAsyncScope();
            try { return await action(request.ServiceProvider.GetRequiredService<IAiAdmin>()); }
            finally { http.HttpContext = null; }
        }
        try
        {
            await db.Database.MigrateAsync();
            var admin = User(); admin.IsPlatformSuperAdmin = true;
            var ordinary = User();
            db.AddRange(admin, ordinary, new StudentProfile { Id = ordinary.Id, Active = true });
            await db.SaveChangesAsync();
            var defaults = await As(admin.Id, x => x.Settings(default));
            Assert.False(defaults.Enabled); Assert.False(defaults.TeacherSuggestionsEnabled); Assert.False(defaults.HasApiKey); Assert.Null(defaults.Revision);
            const string secret = "fixture-not-a-live-api-key";
            var saved = await As(admin.Id, x => x.Save(new() { ApiKey = secret, Model = "fixture", Enabled = true }, default));
            Assert.True(saved.HasApiKey); Assert.NotNull(saved.Revision);
            var persisted = await db.Set<AiProviderSetting>().AsNoTracking().SingleAsync();
            Assert.NotEqual(secret, persisted.ProtectedApiKey);
            Assert.Equal(secret, host.GetRequiredService<IDataProtectionProvider>().CreateProtector("LMS.AvalAI.ApiKey.v1").Unprotect(persisted.ProtectedApiKey));
            Assert.DoesNotContain(secret, System.Text.Json.JsonSerializer.Serialize(saved));
            Assert.Equal(409, (await Assert.ThrowsAsync<UseCaseException>(() => As(admin.Id, x => x.Save(new() { Model = "stale" }, default)))).StatusCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<UseCaseException>(() => As(ordinary.Id, x => x.Settings(default)))).StatusCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<UseCaseException>(() => As(ordinary.Id, x => x.Save(new(), default)))).StatusCode);
            Assert.Equal(403, (await Assert.ThrowsAsync<UseCaseException>(() => As(ordinary.Id, x => x.Chat(new([new("user", "test")], true), default)))).StatusCode);
            var kept = await As(admin.Id, x => x.Save(new() { Model = "fixture", TeacherSuggestionsEnabled = true, ExpectedRevision = saved.Revision }, default));
            Assert.True(kept.HasApiKey); Assert.True(kept.TeacherSuggestionsEnabled); Assert.False(kept.Enabled);
            var deleted = await As(admin.Id, x => x.Save(new() { Model = "fixture", RemoveApiKey = true, ExpectedRevision = kept.Revision }, default));
            Assert.False(deleted.HasApiKey); Assert.False(deleted.Enabled);
            Assert.Equal(409, (await Assert.ThrowsAsync<UseCaseException>(() => As(admin.Id, x => x.Chat(new([new("user", "test")], true), default)))).StatusCode);
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}
