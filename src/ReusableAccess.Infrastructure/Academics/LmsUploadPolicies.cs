using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class LmsUploadPolicies(LmsData data, LmsAccess access, IConfiguration? config = null) : ILmsUploadPolicies
{
    private static readonly Guid SettingsId = new("54c43a8e-3a4d-4305-9027-91ff006032c1");
    private readonly long _transport = UploadLimits.TransportCap(config?[UploadLimits.TransportKey]);

    internal async Task<LmsUploadPolicy> Current(CancellationToken ct)
        => Effective(await data.Read<UploadPolicySetting>().SingleOrDefaultAsync(x => x.Id == SettingsId, ct));

    internal async Task<long> Limit(MediaPurpose purpose, CancellationToken ct)
    {
        var policy = purpose is MediaPurpose.CurriculumFile or MediaPurpose.LessonMaterial or MediaPurpose.TemplateMaterial or
            MediaPurpose.AssignmentPrompt or MediaPurpose.Submission
            ? await Current(ct) : LmsUploadPolicy.Defaults with { TransportBytes = _transport };
        return policy.Limit(purpose);
    }

    public async Task<LmsUploadPolicy> GetAsync(CancellationToken ct)
    {
        await access.Load(ct);
        return await Current(ct);
    }

    public async Task<LmsUploadPolicy> SaveAsync(LmsUploadPolicyEdit input, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        await access.AsPlatform(ct);
        var prompt = Validate(input.Prompt);
        var submission = Validate(input.Submission);
        if (!ValidFileCap(input.ContentFileBytes)) throw LmsError.Invalid("سقف فایل محتوا باید بین یک مِبی‌بایت و سقف انتقال میزبان باشد.");

        var row = await data.Db.Set<UploadPolicySetting>().SingleOrDefaultAsync(x => x.Id == SettingsId, ct);
        if (input.ExpectedRevision != row?.Revision) throw LmsError.Conflict("تنظیمات هم‌زمان تغییر کرده است؛ دوباره بارگیری کنید.");
        if (row is null)
        {
            row = new() { Id = SettingsId };
            data.Db.Add(row);
        }
        row.Revision = Guid.NewGuid();
        row.ContentFileBytes = input.ContentFileBytes;
        row.PromptCount = prompt.MaxFiles;
        row.PromptFileBytes = prompt.MaxFileBytes;
        row.PromptTotalBytes = prompt.MaxTotalBytes;
        row.SubmissionCount = submission.MaxFiles;
        row.SubmissionFileBytes = submission.MaxFileBytes;
        row.SubmissionTotalBytes = submission.MaxTotalBytes;
        return await data.Finish(tx, Effective(row), SettingsId, ct);
    }

    private bool ValidFileCap(long bytes) => bytes >= UploadLimits.MiB && bytes <= _transport;

    private AttachmentQuota Validate(AttachmentQuota? quota)
    {
        if (quota is null || quota.MaxFiles is < 1 or > UploadLimits.AttachmentMaxFiles || !ValidFileCap(quota.MaxFileBytes) ||
            quota.MaxTotalBytes < quota.MaxFileBytes || quota.MaxTotalBytes > UploadLimits.AttachmentMaxTotalBytes)
            throw LmsError.Invalid("سقف پیوست معتبر نیست: ۱ تا ۸ فایل، حجم هر فایل حداکثر تا سقف انتقال میزبان و حجم کل حداقل برابر سقف هر فایل.");
        return quota;
    }

    private LmsUploadPolicy Effective(UploadPolicySetting? row)
    {
        var policy = row is null ? LmsUploadPolicy.Defaults : new LmsUploadPolicy(row.ContentFileBytes,
            new(row.PromptCount, row.PromptFileBytes, row.PromptTotalBytes),
            new(row.SubmissionCount, row.SubmissionFileBytes, row.SubmissionTotalBytes), _transport, row.Revision);
        return policy.ConstrainTransport(_transport);
    }
}
