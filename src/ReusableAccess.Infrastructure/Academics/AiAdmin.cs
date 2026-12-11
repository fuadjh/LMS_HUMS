using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using ReusableAccess.Application.Academics;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

// Per-process admission gate; no background jobs, conversation store, tools or LMS context retrieval.
internal sealed class AiAdminGate
{
    internal SemaphoreSlim Slot { get; } = new(1, 1);
}

internal sealed class AiAdmin(LmsData data, LmsAccess access, AvalaiClient client, IDataProtectionProvider protection, AiAdminGate gate) : IAiAdmin
{
    private readonly IDataProtector _keys = protection.CreateProtector("LMS.AvalAI.ApiKey.v1");
    private static AiAdminSettings View(AiProviderSetting row, bool exists) => new(row.Enabled, AiAdminValidation.BaseUrl,
        row.Model, row.SystemPrompt, row.MaxOutputTokens, row.TokenLimitField, row.TimeoutSeconds,
        row.ProtectedApiKey.Length > 0, exists ? row.Revision : null, exists ? row.UpdatedUtc : null, row.TeacherSuggestionsEnabled);

    public async Task<AiAdminSettings> Settings(CancellationToken ct)
    {
        await access.AsPlatform(ct);
        var row = await data.Read<AiProviderSetting>().SingleOrDefaultAsync(x => x.Id == 1, ct);
        return View(row ?? new(), row is not null);
    }

    public async Task<AiAdminSettings> Save(AiAdminSettingsEdit input, CancellationToken ct)
    {
        await access.AsPlatform(ct);
        AiAdminValidation.Settings(input);
        try
        {
            await using var tx = await data.Transaction(ct);
            var row = await data.Db.Set<AiProviderSetting>().SingleOrDefaultAsync(x => x.Id == 1, ct);
            if (input.ExpectedRevision != row?.Revision)
                throw LmsError.Conflict("تنظیمات در نشست دیگری عوض شده است؛ ابتدا دوباره بارگیری کنید.");
            var protectedKey = input.RemoveApiKey ? "" : row?.ProtectedApiKey ?? "";
            if (!string.IsNullOrWhiteSpace(input.ApiKey)) protectedKey = _keys.Protect(input.ApiKey.Trim());
            if (protectedKey.Length > 4000) throw LmsError.Invalid("طول کلید بیش از ظرفیت مجاز است.");
            if ((input.Enabled || input.TeacherSuggestionsEnabled) && protectedKey.Length == 0) throw LmsError.Invalid("برای فعال‌سازی، کلید API را ثبت کنید.");
            if (row is null) { row = new(); data.Db.Add(row); }
            row.Enabled = input.Enabled;
            row.TeacherSuggestionsEnabled = input.TeacherSuggestionsEnabled;
            row.Model = input.Model?.Trim() ?? "";
            row.SystemPrompt = input.SystemPrompt?.Trim() ?? "";
            row.MaxOutputTokens = input.MaxOutputTokens;
            row.TokenLimitField = input.TokenLimitField!;
            row.TimeoutSeconds = input.TimeoutSeconds;
            row.ProtectedApiKey = protectedKey;
            row.Revision = Guid.NewGuid();
            row.UpdatedUtc = data.Now;
            return await data.Finish(tx, View(row, true), null, ct);
        }
        catch (DbUpdateConcurrencyException) { throw LmsError.Conflict("تنظیمات هم‌زمان تغییر کرد؛ دوباره بارگیری کنید."); }
    }

    public async Task<AiAdminChatReply> Chat(AiAdminChatInput input, CancellationToken ct)
    {
        await access.AsPlatform(ct);
        var messages = AiAdminValidation.Messages(input);
        var settings = await data.Read<AiProviderSetting>().SingleOrDefaultAsync(x => x.Id == 1, ct);
        if (settings is not { Enabled: true } || settings.ProtectedApiKey.Length == 0)
            throw new UseCaseException(409, "اتصال آزمایشی غیرفعال یا پیکربندی ناقص است؛ تنظیمات را ذخیره کنید.");
        // Validate persisted limits too; the caller cannot override model, system prompt or token budget.
        AiAdminValidation.Settings(new()
        {
            Enabled = true, Model = settings.Model, SystemPrompt = settings.SystemPrompt,
            MaxOutputTokens = settings.MaxOutputTokens, TokenLimitField = settings.TokenLimitField, TimeoutSeconds = settings.TimeoutSeconds
        });
        if (!await gate.Slot.WaitAsync(0, ct)) throw new UseCaseException(429, "یک درخواست آزمایشی دیگر در حال اجراست؛ پس از پایان آن اقدام کنید.");
        try
        {
            string key;
            try { key = _keys.Unprotect(settings.ProtectedApiKey); }
            catch (Exception e) when (e is CryptographicException or FormatException)
            { throw new UseCaseException(503, "بازکردن کلید ذخیره‌شده ممکن نیست؛ کلیدهای Data Protection سرور را بازیابی یا کلید API را دوباره ثبت کنید."); }
            return await client.Chat(settings, key, messages, ct);
        }
        finally { gate.Slot.Release(); }
    }
}
