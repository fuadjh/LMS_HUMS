using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ReusableAccess.Application.Academics;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class TeacherAi(LmsData data, LmsAccess access, LmsOfferings offerings, AvalaiClient client,
    IDataProtectionProvider protection, AiAdminGate gate) : ITeacherAi
{
    private readonly ITimeLimitedDataProtector _tickets = protection.CreateProtector("LMS.TeacherAI.Outline.v1").ToTimeLimitedDataProtector();
    private readonly IDataProtector _keys = protection.CreateProtector("LMS.AvalAI.ApiKey.v1");
    private sealed record Ticket(Guid Actor, Guid Offering, Guid Revision, Guid Version, Guid Settings, string? Section);

    internal static bool Ready(AiProviderSetting? settings) => settings is { TeacherSuggestionsEnabled: true } &&
        !string.IsNullOrWhiteSpace(settings.ProtectedApiKey) && !string.IsNullOrWhiteSpace(settings.Model);
    internal static IQueryable<Chapter> Existing(LmsData data, Guid offering) => data.Read<Chapter>()
        .Where(c => c.OfferingId == offering && (!c.Retired || c.PendingBaseId != null));

    private async Task<(OfferingInfo Info, AiProviderSetting Settings)> Eligibility(Guid offering, CancellationToken ct)
    {
        var info = await offerings.Editable(offering, LmsPermissions.Content, ct);
        if (info.Offering.LeadId != access.ActorId) throw LmsError.Denied();
        var settings = await data.Read<AiProviderSetting>().SingleOrDefaultAsync(s => s.Id == 1, ct);
        if (!Ready(settings)) throw LmsError.Conflict("پیشنهاد هوش مصنوعی فعال نیست یا تنظیمات اتصال کامل نیست.");
        return (info, settings!);
    }
    private async Task RequireEmpty(Guid offering, CancellationToken ct)
    {
        if (await Existing(data, offering).AnyAsync(ct))
            throw LmsError.Conflict("ساختار ارائه دیگر خالی نیست. هیچ موردی جایگزین یا حذف نشد.");
    }
    private async Task<CourseSyllabusVersion> Source(OfferingInfo info, CancellationToken ct) =>
        await CourseSyllabi.LatestPublished(data, info.Course.Id, ct) ??
        throw LmsError.Conflict("برای این درس کریکولوم رسمی منتشر نشده است؛ درخواستی به AvalAI ارسال نشد.");

    public async Task<TeacherAiPreparation> Prepare(Guid offering, CancellationToken ct)
    {
        var (info, _) = await Eligibility(offering, ct);
        await RequireEmpty(offering, ct);
        var row = await Source(info, ct);
        var sections = TeacherAiDraft.Ordered(CourseSyllabi.View(row).Document.Topics)
            .Select(t => new TeacherAiScopeOption(t.Topic.Id, t.Topic.Title, t.Topic.Kind, t.Depth)).ToArray();
        if (sections.Length == 0) throw LmsError.Conflict("نسخهٔ رسمی بند آموزشی برای پیشنهاد ندارد.");
        var o = info.Offering;
        return new(o.Revision, row.Id, row.Number, o.DraftIntroduction ?? o.PublishedIntroduction, sections);
    }

    public async Task<TeacherAiProposal> Generate(Guid offering, TeacherAiGenerate input, CancellationToken ct)
    {
        var (info, settings) = await Eligibility(offering, ct);
        if (!input.AcceptExternalTransfer) throw LmsError.Invalid("ابتدا ارسال بندهای کریکولوم و احتمال مصرف اعتبار را تأیید کنید.");
        StudioTemplates.RequireRevision(info.Offering.Revision, input.ExpectedRevision);
        await RequireEmpty(offering, ct);
        var row = await Source(info, ct);
        if (row.Id != input.VersionId) throw SourceChanged();
        var document = CourseSyllabi.View(row).Document;
        var selected = TeacherAiDraft.Scope(document.Topics, input.SectionId);
        var payload = TeacherAiDraft.Transfer(document, selected);
        AiAdminValidation.Settings(new() { Enabled = true, Model = settings.Model, MaxOutputTokens = settings.MaxOutputTokens,
            TokenLimitField = settings.TokenLimitField, TimeoutSeconds = settings.TimeoutSeconds });
        if (!await gate.Slot.WaitAsync(0, ct)) throw new UseCaseException(429, "یک درخواست هوش مصنوعی در حال اجراست؛ کمی بعد دوباره اقدام کنید.");
        AiAdminChatReply reply;
        try
        {
            string key;
            try { key = _keys.Unprotect(settings.ProtectedApiKey); }
            catch (Exception ex) when (ex is CryptographicException or FormatException)
            { throw new UseCaseException(503, "کلید اتصال روی سرور قابل بازیابی نیست؛ به مدیر سامانه اطلاع دهید."); }
            reply = await client.Suggest(settings, key, TeacherAiDraft.Prompt, payload, TeacherAiDraft.Format, ct);
        }
        finally { gate.Slot.Release(); }

        TeacherAiOutline outline;
        try { outline = TeacherAiDraft.Validate(JsonSerializer.Deserialize<TeacherAiOutline>(reply.Text, TeacherAiDraft.Json), selected.Length); }
        catch (Exception ex) when (ex is JsonException or UseCaseException)
        { throw new UseCaseException(502, "پیشنهاد دریافتی ناقص یا نامعتبر است؛ محدوده یا تنظیمات مدل را بررسی کنید. چیزی ذخیره نشد."); }
        var ticket = new Ticket(access.ActorId, offering, input.ExpectedRevision, row.Id, settings.Revision, input.SectionId);
        var references = selected.Select((t, i) => new TeacherAiReference(i + 1, t.Id, t.Title, t.Kind, t.Hours)).ToArray();
        data.Resource(offering);
        return new(_tickets.Protect(JsonSerializer.Serialize(ticket), TimeSpan.FromHours(1)), row.Number, references, outline);
    }

    public async Task<LearningSaved> Apply(Guid offering, TeacherAiApply input, CancellationToken ct)
    {
        try
        {
            await using var tx = await data.Transaction(ct);
            var (info, settings) = await Eligibility(offering, ct);
            var ticket = ReadTicket(input.Ticket);
            if (ticket.Actor != access.ActorId || ticket.Offering != offering) throw LmsError.Denied();
            if (ticket.Settings != settings.Revision) throw LmsError.Conflict("تنظیمات هوش مصنوعی تغییر کرده است؛ ثبت انجام نشد.");
            var o = await data.Find<Offering>(offering, ct);
            StudioTemplates.RequireRevision(o.Revision, ticket.Revision);
            await RequireEmpty(offering, ct);
            var row = await Source(info, ct);
            if (row.Id != ticket.Version) throw SourceChanged();
            var selected = TeacherAiDraft.Scope(CourseSyllabi.View(row).Document.Topics, ticket.Section);
            var outline = TeacherAiDraft.Validate(input.Outline, selected.Length);
            if (string.IsNullOrWhiteSpace(o.DraftIntroduction ?? o.PublishedIntroduction)) o.DraftIntroduction = outline.Introduction;
            for (var i = 0; i < outline.Chapters.Length; i++)
            {
                var item = outline.Chapters[i];
                var chapter = new Chapter { OfferingId = offering, Position = i + 1, Active = true, WorkspaceManaged = true,
                    Title = item.Title, Summary = item.Summary };
                data.Db.Add(chapter);
                for (var j = 0; j < item.Lessons.Length; j++)
                {
                    var lesson = item.Lessons[j];
                    data.Db.Add(new Lesson { ChapterId = chapter.Id, Position = j + 1, Active = true, Title = lesson.Title, Summary = lesson.Summary });
                }
            }
            o.Revision = Guid.NewGuid();
            return await data.Finish(tx, new LearningSaved(o.Revision), offering, ct);
        }
        catch (DbUpdateConcurrencyException) { throw Concurrent(); }
        catch (SqlException ex) when (ex.Number == 1205) { throw Concurrent(); }
    }

    private Ticket ReadTicket(string? value)
    {
        if (value is not { Length: > 0 and <= 2048 }) throw Expired();
        try { return JsonSerializer.Deserialize<Ticket>(_tickets.Unprotect(value)) ?? throw Expired(); }
        catch (Exception ex) when (ex is CryptographicException or FormatException or JsonException) { throw Expired(); }
    }
    private static UseCaseException Expired() => LmsError.Conflict("اعتبار پیشنهاد تمام شده یا قابل بررسی نیست؛ چیزی ذخیره نشد.");
    private static UseCaseException SourceChanged() => LmsError.Conflict("نسخهٔ رسمی کریکولوم تغییر کرده است؛ برای نسخهٔ جدید دوباره پیشنهاد بگیرید.");
    private static UseCaseException Concurrent() => LmsError.Conflict("ساختار هم‌زمان تغییر کرد؛ ثبت انجام نشد.");
}
