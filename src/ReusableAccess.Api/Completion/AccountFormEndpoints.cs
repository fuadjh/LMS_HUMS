using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using ReusableAccess.Api.Components.Identity;
using ReusableAccess.Application.Accounts;
using ReusableAccess.Application.Completion;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Infrastructure.Academics;
using System.Security.Claims;

namespace ReusableAccess.Api.Completion;

public static class AccountFormEndpoints
{
    public static string Local(string? value)
        => !string.IsNullOrWhiteSpace(value) &&
           value.StartsWith('/') &&
           !value.StartsWith("//") &&
           !value.Contains('\\') &&
           !value.Any(char.IsControl)
            ? value : "/";

    private static IResult Return(HttpContext c, LoginOutcome result, string? returnUrl)
    {
        if (!c.Items.ContainsKey("lms-audit-outcome"))
            OperationalAudit.Outcome(c, result.Succeeded ? "success" : result.ChallengeId.HasValue ? "challenge-issued" : "failed");
        var target = Local(returnUrl);

        if (result.Succeeded)
            return Results.LocalRedirect(target);

        if (result.ChallengeId.HasValue)
        {
            var page = result.PasswordChangeRequired
                ? "ChangeRequired" : "Challenge";

            return Results.LocalRedirect(
                $"/Account/{page}?id={result.ChallengeId}" +
                $"&returnUrl={Uri.EscapeDataString(target)}");
        }

        return Results.LocalRedirect(
            "/Account/Login?error=1&returnUrl=" +
            Uri.EscapeDataString(target));
    }

    public static void MapAccountForms(this WebApplication app)
    {
        var forms = app.MapGroup("/account/form")
            .AllowAnonymous()
            .RequireRateLimiting("account");

        forms.AddEndpointFilter(async (context, next) =>
        {
            try
            {
                await context.HttpContext.RequestServices
                    .GetRequiredService<IAntiforgery>()
                    .ValidateRequestAsync(context.HttpContext);
            }
            catch (AntiforgeryValidationException)
            {
                return Results.BadRequest(
                    "درخواست ضد-CSRF معتبر نیست؛ صفحه را تازه‌سازی کنید.");
            }

            try
            {
                return await next(context);
            }
            catch (UseCaseException error)
            {
                OperationalAudit.Outcome(context.HttpContext, error.StatusCode == 429 ? "rate-limited" : "failed");
                var form = await context.HttpContext.Request.ReadFormAsync();

                var page = context.HttpContext.Request.Path.Value?
                    .Split('/').Last() switch
                {
                    "register" => "Register",
                    "recovery" => "Recovery",
                    "reset" => "Reset",
                    "challenge" => "Challenge",
                    "change-required" => "ChangeRequired",
                    _ => "Login"
                };

                var id = Guid.TryParse(form["id"].ToString(), out var parsed)
                    ? parsed.ToString() : "";

                return Results.LocalRedirect(
                    $"/Account/{page}?error=1&id={id}&returnUrl=" +
                    Uri.EscapeDataString(Local(form["returnUrl"].ToString())));
            }
        });

        forms.MapPost("/password",
            async (HttpContext c, IAccountWorkflow w, CancellationToken ct) =>
            {
                var f = await c.Request.ReadFormAsync(ct);

                return Return(c, await w.PasswordAsync(
                    f["nationalId"].ToString(),
                    f["password"].ToString(),
                    f["remember"].ToString() == "on", ct),
                    f["returnUrl"].ToString());
            });

        forms.MapPost("/challenge",
            async (HttpContext c, IAccountWorkflow w, CancellationToken ct) =>
            {
                var f = await c.Request.ReadFormAsync(ct);
                var id = Guid.TryParse(f["id"].ToString(), out var parsed)
                    ? parsed : Guid.Empty;

                return Return(c,
                    await w.VerifyLoginAsync(id, f["code"].ToString(), ct),
                    f["returnUrl"].ToString());
            });

        forms.MapPost("/change-required",
            async (HttpContext c, IAccountWorkflow w, CancellationToken ct) =>
            {
                var f = await c.Request.ReadFormAsync(ct);

                if (f["password"].ToString() != f["confirm"].ToString())
                    throw new UseCaseException(400, "تکرار گذرواژه یکسان نیست.");

                var id = Guid.TryParse(f["id"].ToString(), out var parsed)
                    ? parsed : Guid.Empty;

                return Return(c,
                    await w.ChangeRequiredPasswordAsync(
                        id, f["password"].ToString(), ct),
                    f["returnUrl"].ToString());
            });

        forms.MapPost("/register",
            async (HttpContext c, IAccountWorkflow w, CancellationToken ct) =>
            {
                var f = await c.Request.ReadFormAsync(ct);

                if (f["password"].ToString() != f["confirm"].ToString())
                    throw new UseCaseException(400, "تکرار گذرواژه یکسان نیست.");

                await w.RegisterAsync(new CreateUserInput
                {
                    FirstName = f["firstName"].ToString(),
                    LastName = f["lastName"].ToString(),
                    OrganizationalCode = f["organizationalCode"].ToString(),
                    NationalId = f["nationalId"].ToString(),
                    Email = f["email"].ToString(),
                    Mobile = f["mobile"].ToString(),
                    Password = f["password"].ToString()
                }, ct);

                return Results.LocalRedirect(
                    "/Account/Login?done=registered&returnUrl=" +
                    Uri.EscapeDataString(Local(f["returnUrl"].ToString())));
            });

        forms.MapPost("/recovery",
            async (HttpContext c, IAccountWorkflow w, CancellationToken ct) =>
            {
                var f = await c.Request.ReadFormAsync(ct);

                OperationalAudit.Outcome(c, "request-accepted");
                var id = await w.RequestRecoveryAsync(
                    f["nationalId"].ToString(), ct);

                return Results.LocalRedirect(
                    $"/Account/Reset?id={id}&returnUrl=" +
                    Uri.EscapeDataString(Local(f["returnUrl"].ToString())));
            });

        forms.MapPost("/reset",
            async (HttpContext c, IAccountWorkflow w, CancellationToken ct) =>
            {
                var f = await c.Request.ReadFormAsync(ct);

                if (f["password"].ToString() != f["confirm"].ToString())
                    throw new UseCaseException(400, "تکرار گذرواژه یکسان نیست.");

                var id = Guid.TryParse(f["id"].ToString(), out var parsed)
                    ? parsed : Guid.Empty;

                await w.ResetRecoveredPasswordAsync(
                    id, f["code"].ToString(), f["password"].ToString(), ct);

                return Results.LocalRedirect(
                    "/Account/Login?done=reset&returnUrl=" +
                    Uri.EscapeDataString(Local(f["returnUrl"].ToString())));
            });

        app.MapGet("/connect/logout", async (HttpContext c, IConfiguration config, IAntiforgery anti) =>
        {
            c.Response.Headers.CacheControl = "no-store";
            c.Response.Headers["Referrer-Policy"] = "no-referrer";

            var request = c.GetOpenIddictServerRequest();
            if (request is null)
                return Results.BadRequest("درخواست خروج معتبر نیست.");

            await LoadLogoutIdentityAsync(c);
            var confirmed = request.HasParameter(LmsLogoutConfirmation.ParameterName);
            if (confirmed && !await VerifyWebLogoutAsync(c, config, request))
                return Results.BadRequest("تأیید خروج معتبر نیست یا نشست ورود تغییر کرده است.");

            var tokens = anti.GetAndStoreTokens(c);
            var fields = new Dictionary<string, string?>
            {
                ["client_id"] = request.ClientId,
                ["id_token_hint"] = request.IdTokenHint,
                ["post_logout_redirect_uri"] = request.PostLogoutRedirectUri,
                ["state"] = request.State,
                [LmsLogoutConfirmation.ParameterName] =
                    (string?)request.GetParameter(LmsLogoutConfirmation.ParameterName)
            };

            return (IResult)new RazorComponentResult<AuthLogoutDocument>(new
            {
                Action = $"{c.Request.PathBase}{c.Request.Path}",
                Fields = fields,
                AntiforgeryField = tokens.FormFieldName,
                AntiforgeryValue = tokens.RequestToken,
                AutoSubmit = confirmed
            });
        }).AllowAnonymous();

        app.MapPost("/connect/logout", async (
            HttpContext c, IConfiguration config, IAntiforgery anti, IAccountWorkflow workflow) =>
        {
            var request = c.GetOpenIddictServerRequest();
            if (request is null)
                return Results.BadRequest("درخواست خروج معتبر نیست.");

            c.Response.Headers["Referrer-Policy"] = "no-referrer";
            await LoadLogoutIdentityAsync(c);
            try
            {
                await anti.ValidateRequestAsync(c);
            }
            catch (AntiforgeryValidationException)
            {
                return Results.BadRequest("درخواست خروج معتبر نیست؛ دوباره از پنل تلاش کنید.");
            }

            if (request.HasParameter(LmsLogoutConfirmation.ParameterName) &&
                !await VerifyWebLogoutAsync(c, config, request))
                return Results.BadRequest("تأیید خروج معتبر نیست یا نشست ورود تغییر کرده است.");

            var landing = new Uri(GetWebOrigin(config), "./").AbsoluteUri;
            await workflow.SignOutAsync();

            // OpenIddict uses the registered callback if supplied; otherwise use the configured Web home.
            return Results.SignOut(
                new AuthenticationProperties { RedirectUri = landing },
                [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
        }).AllowAnonymous();
    }

    private static async Task LoadLogoutIdentityAsync(HttpContext c)
    {
        var cookie = await c.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        c.User = cookie.Succeeded && cookie.Principal is not null
            ? cookie.Principal
            : new ClaimsPrincipal(new ClaimsIdentity());
    }

    private static async Task<bool> VerifyWebLogoutAsync(
        HttpContext c, IConfiguration config, OpenIddictRequest request)
    {
        var callback = new Uri(GetWebOrigin(config), "signout-callback-oidc").AbsoluteUri;
        var proof = (string?)request.GetParameter(LmsLogoutConfirmation.ParameterName);

        if (request.ClientId != LmsLogoutConfirmation.ClientId ||
            !string.Equals(request.PostLogoutRedirectUri, callback, StringComparison.Ordinal) ||
            !LmsLogoutConfirmation.IsValid(config["Authentication:OpenIddict:ClientSecret"],
                proof, request.IdTokenHint, callback, request.State))
            return false;

        var hint = await c.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        if (!hint.Succeeded ||
            !Guid.TryParse(hint.Principal?.FindFirstValue(OpenIddictConstants.Claims.Subject), out var hintedUser))
            return false;

        if (c.User.Identity?.IsAuthenticated != true)
            return true; // Already no Identity session in this browser.

        return Guid.TryParse(c.User.FindFirstValue(ClaimTypes.NameIdentifier), out var sessionUser) &&
               sessionUser == hintedUser;
    }

    private static Uri GetWebOrigin(IConfiguration config)
    {
        if (!Uri.TryCreate(config["Hosting:WebOrigin"] ?? "https://localhost:7136/",
                UriKind.Absolute, out var web) ||
            web.Scheme != Uri.UriSchemeHttps || web.UserInfo.Length != 0 ||
            web.Query.Length != 0 || web.Fragment.Length != 0)
            throw new InvalidOperationException("Hosting:WebOrigin must be a valid HTTPS base URL.");

        return web;
    }
}

    
