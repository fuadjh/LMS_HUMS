using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using ReusableAccess.Contracts;
using ReusableAccess.Web.Ui;
using System.Security.Cryptography.X509Certificates;

namespace ReusableAccess.Web.Completion;

public sealed record ApiPermissionRequirement(string Key)
    : IAuthorizationRequirement;

public sealed class ApiPermissionHandler(ConsoleApi api)
    : AuthorizationHandler<ApiPermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ApiPermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated == true &&
            await api.AllowedAsync(requirement.Key, context.User))
        {
            context.Succeed(requirement);
        }
    }
}

public static class CompletionWebExtensions
{
    public static IServiceCollection AddCompletionWeb(
        this IServiceCollection services,
        IConfiguration config,
        IHostEnvironment environment)
    {
        services.Configure<AuthenticationOptions>(o =>
            o.DefaultForbidScheme =
                CookieAuthenticationDefaults.AuthenticationScheme);

        services.AddScoped<ConsoleApi>();
        services.AddScoped<BundleManagementService>();
        services.AddScoped<IAuthorizationHandler, ApiPermissionHandler>();
        services.AddScoped<ManagedUsersService>();
        services.AddAuthorization(o =>
        {
            o.AddPolicy("ConsoleAdmin", p =>
                p.RequireAuthenticatedUser()
                    .AddRequirements(new ApiPermissionRequirement("admin")));

            foreach (var key in PermissionCatalog.All.Keys)
            {
                o.AddPolicy("Console:" + key, p =>
                    p.RequireAuthenticatedUser()
                        .AddRequirements(new ApiPermissionRequirement(key)));
            }
        });

        var name = config["Deployment:ApplicationName"] ?? "ReusableAccess";

        var dp = services.AddDataProtection()
            .SetApplicationName(name + ".Web");

        var keys = config["Deployment:DataProtectionKeysPath"];

        if (!string.IsNullOrWhiteSpace(keys))
            dp.PersistKeysToFileSystem(new DirectoryInfo(keys));

        if (!environment.IsDevelopment())
        {
            if (string.IsNullOrWhiteSpace(keys))
                throw new InvalidOperationException(
                    "Configure persistent Data Protection keys for Web.");

            var path = config["Certificates:DataProtection:Path"]
                ?? throw new InvalidOperationException(
                    "Configure Data Protection certificate for Web.");

            var cert = X509CertificateLoader.LoadPkcs12FromFile(
                path, config["Certificates:DataProtection:Password"],
                X509KeyStorageFlags.EphemeralKeySet);

            if (!cert.HasPrivateKey)
                throw new InvalidOperationException(
                    "Data Protection certificate requires a private key.");

            dp.ProtectKeysWithCertificate(cert);
        }

       

        services.PostConfigure<CookieAuthenticationOptions>(
            CookieAuthenticationDefaults.AuthenticationScheme, o =>
            {
                o.Cookie.Name = "." +
                    string.Concat(name.Where(
                        c => char.IsAsciiLetterOrDigit(c) || c == '-')) +
                    ".Web.Auth";

                o.Events.OnRedirectToAccessDenied = async c =>
                {
                    c.Response.StatusCode = 403;
                    c.Response.ContentType = "text/html; charset=utf-8";

                    await c.Response.WriteAsync(
                        "<!doctype html><html lang='fa' dir='rtl'>" +
                        "<meta charset='utf-8'>" +
                        "<link rel='stylesheet' href='/css/access-glass.css'>" +
                        "<body><main class='ra-auth-wrap'>" +
                        "<section class='glass ra-card'>" +
                        "<h1>۴۰۳ — دسترسی مجاز نیست</h1>" +
                        "<p>این حساب مجوز مشاهدهٔ صفحه را ندارد.</p>" +
                        "<a href='/console'>بازگشت به پنل</a>" +
                        "</section></main></body></html>");
                };
            });

        return services;
    }

    public static void MapCompletionWebEndpoints(this WebApplication app)
    {
        app.Use(async (c, next) =>
        {
            c.Response.Headers["X-Content-Type-Options"] = "nosniff";
            c.Response.Headers["Referrer-Policy"] = "no-referrer";
            c.Response.Headers["Content-Security-Policy"] =
                "frame-ancestors 'none'; base-uri 'self'; object-src 'none'";

            if (c.Request.Path.StartsWithSegments("/console") ||
                c.Request.Path.StartsWithSegments("/bff"))
                c.Response.Headers.CacheControl = "no-store";

            await next(c);
        });

        app.MapPost("/console/logout", async (
    HttpContext c, IAntiforgery anti, IOptionsMonitor<OpenIdConnectOptions> oidcOptions) =>
        {
            try
            {
                await anti.ValidateRequestAsync(c);
            }
            catch (AntiforgeryValidationException)
            {
                return Results.BadRequest("درخواست معتبر نیست؛ صفحه را تازه‌سازی کنید.");
            }

            var oidc = oidcOptions.Get(OpenIdConnectDefaults.AuthenticationScheme);
            var secret = oidc.ClientSecret;
            if (oidc.AuthenticationMethod != OpenIdConnectRedirectBehavior.RedirectGet ||
                oidc.ClientId != LmsLogoutConfirmation.ClientId || string.IsNullOrWhiteSpace(secret))
                return LogoutUnavailable(c);

            // Build the standard OIDC request while the ID token is still in the Web ticket.
            await c.SignOutAsync(OpenIdConnectDefaults.AuthenticationScheme,
                new AuthenticationProperties { RedirectUri = "/" });

            if (c.Response.HasStarted)
                return Results.Empty;

            var location = c.Response.Headers.Location.ToString();
            if (c.Response.StatusCode != StatusCodes.Status302Found ||
                !Uri.TryCreate(location, UriKind.Absolute, out var endpoint) ||
                endpoint.Scheme != Uri.UriSchemeHttps ||
                endpoint.UserInfo.Length != 0 || endpoint.Fragment.Length != 0)
                return LogoutUnavailable(c);

            var query = QueryHelpers.ParseQuery(endpoint.Query);
            var idToken = query["id_token_hint"].ToString();
            var callback = query["post_logout_redirect_uri"].ToString();
            var state = query["state"].ToString();
            if (query["id_token_hint"].Count != 1 || query["post_logout_redirect_uri"].Count != 1 ||
                query["state"].Count != 1 || idToken.Length == 0 || callback.Length == 0 ||
                state.Length == 0 || query.ContainsKey(LmsLogoutConfirmation.ParameterName))
                return LogoutUnavailable(c);

            if (query.TryGetValue("client_id", out var client))
            {
                if (client.Count != 1 || client[0] != LmsLogoutConfirmation.ClientId)
                    return LogoutUnavailable(c);
            }
            else
            {
                location = QueryHelpers.AddQueryString(location, "client_id", LmsLogoutConfirmation.ClientId);
            }

            var proof = LmsLogoutConfirmation.Create(secret, idToken, callback, state);
            location = QueryHelpers.AddQueryString(location, LmsLogoutConfirmation.ParameterName, proof);

            await c.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            c.Response.Headers.CacheControl = "no-store";
            return Results.Redirect(location);
        }).RequireAuthorization();

        static IResult LogoutUnavailable(HttpContext c)
        {
            c.Response.Headers.Remove("Location");
            return Results.Problem(
                statusCode: StatusCodes.Status502BadGateway,
                title: "خروج کامل نشد؛ صفحه را دوباره باز کنید و مجدداً تلاش کنید.");
        }

    }
}