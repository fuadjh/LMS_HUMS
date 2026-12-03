using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Domain.Identity;
using ReusableAccess.Infrastructure.Identity;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class OfferingRosterEnrollment(LmsData data, LmsAccess access, LmsFiles files,
    LmsEnrollments enrollments, IDataProtectionProvider protection) : IOfferingRosterEnrollment
{
    private readonly IDataProtector _confirmation = protection.CreateProtector("ReusableAccess.Lms.OfferingRosterConfirmation.v1");
    private static readonly string[] Columns = ["national_id"];
    private sealed record SourceRow(int Line, string Code, string? Error);
    private sealed record Planned(int Line, Guid StudentId, Guid StudyId);
    private sealed record Plan(RosterEnrollmentRow[] Rows, Planned[] Ready);

    public async Task<RosterEnrollmentResult> Preview(Guid offeringId, string view, RosterEnrollmentInput input, CancellationToken ct)
    {
        var info = await GetTarget(offeringId, view, input, ct);
        var source = await ReadSource(offeringId, input, ct);
        var now = data.Now;
        LmsAccess.DemandRosterEnrollmentWindow(info, now);
        var plan = await BuildPlan(info, view, input.WorkbookId.HasValue, source, now, ct);
        if (plan.Ready.Length == 0) return new(plan.Rows);

        var validUntil = now.AddMinutes(10);
        if (validUntil > info.Term.EnrollClosesUtc) validUntil = info.Term.EnrollClosesUtc;
        var payload = Proof(info, view, input.WorkbookId, source, plan.Ready, validUntil.ToUnixTimeSeconds());
        return new(plan.Rows, _confirmation.Protect(payload), validUntil);
    }

    public async Task<RosterEnrollmentResult> Apply(Guid offeringId, string view, RosterEnrollmentInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.Confirmation) || input.Confirmation.Length > 1024)
            throw LmsError.Invalid("ابتدا پیش‌نمایش معتبر همین فهرست را بگیرید.");
        _ = await GetTarget(offeringId, view, input, ct);
        var supplied = OpenProof(input.Confirmation);
        if (!TryGetExpiry(supplied, data.Now, out var expires))
            throw LmsError.Conflict("پیش‌نمایش منقضی شده است؛ دوباره پیش‌نمایش بگیرید.");
        // Parse and bound the uploaded worksheet before acquiring the enrollment transaction.
        var source = await ReadSource(offeringId, input, ct);
        await using var tx = await data.Transaction(ct);
        await access.Reload(ct);
        var info = await GetTarget(offeringId, view, input, ct);
        if (input.WorkbookId is { } workbook) _ = await Workbook(offeringId, workbook, ct);
        var now = data.Now;
        var plan = await BuildPlan(info, view, input.WorkbookId.HasValue, source, now, ct);
        now = data.Now;
        LmsAccess.DemandRosterEnrollmentWindow(info, now);
        if (plan.Ready.Length == 0 || now.ToUnixTimeSeconds() >= expires ||
            !Matches(supplied, info, view, input.WorkbookId, source, plan.Ready, expires))
            throw LmsError.Conflict("پیش‌نمایش منقضی شده یا پرونده‌ها و ردیف‌های آماده تغییر کرده‌اند؛ دوباره پیش‌نمایش بگیرید.");

        var reason = input.WorkbookId.HasValue ? "افزودن از اکسلِ ارائه" : "افزودن تکی از فهرست ارائه";
        foreach (var ready in plan.Ready)
            enrollments.AddActiveEnrollment(offeringId, ready.StudyId, now, reason);
        var rows = plan.Rows.Select(row => row.State == RosterEnrollmentState.Ready
            ? row with { State = RosterEnrollmentState.Added } : row).ToArray();
        return await data.Finish(tx, new RosterEnrollmentResult(rows), offeringId, ct);
    }

    private async Task<OfferingInfo> GetTarget(Guid offeringId, string view, RosterEnrollmentInput input, CancellationToken ct)
    {
        var hasId = !string.IsNullOrWhiteSpace(input.NationalId);
        if (hasId == input.WorkbookId.HasValue || input.WorkbookId == Guid.Empty || input.NationalId is { Length: > 50 })
            throw LmsError.Invalid("کد ملی یک دانشجو یا فایل اکسل را وارد کنید؛ نه هر دو.");

        await access.Load(ct);
        var info = await access.Offering(offeringId, ct);
        if (!access.CanAddToRoster(info, view, input.WorkbookId.HasValue)) throw LmsError.Missing();
        LmsAccess.DemandRosterEnrollmentWindow(info, data.Now);
        return info;
    }

    private async Task<SourceRow[]> ReadSource(Guid offeringId, RosterEnrollmentInput input, CancellationToken ct)
    {
        if (input.WorkbookId is not { } id)
            return [new(1, IdentityRules.NormalizeDigits(input.NationalId), null)];

        var media = await Workbook(offeringId, id, ct);
        await using var stream = files.Open(media);
        return RosterWorkbook.ReadRaw(stream, Columns, [0], strict: true)
            .Select(r => new SourceRow(r.Line, IdentityRules.NormalizeDigits(r.Values[0]), r.Error)).ToArray();
    }

    private async Task<Media> Workbook(Guid offeringId, Guid id, CancellationToken ct)
    {
        var oldest = data.Now.AddDays(-1);
        var owner = access.ActorId;
        return await data.Read<Media>().SingleOrDefaultAsync(m => m.Id == id && m.OwnerId == owner && m.TargetId == offeringId &&
            m.Purpose == MediaPurpose.OfferingRosterExcel && m.Extension == ".xlsx" && m.Bytes > 0 && m.Bytes <= UploadLimits.RosterBytes &&
            m.CreatedUtc >= oldest, ct) ?? throw LmsError.Missing();
    }

    private async Task<Plan> BuildPlan(OfferingInfo info, string view, bool workbook, SourceRow[] source, DateTimeOffset now, CancellationToken ct)
    {
        var duplicates = source.GroupBy(r => r.Code, StringComparer.Ordinal).Where(g => g.Count() > 1)
            .Select(g => g.Key).ToHashSet(StringComparer.Ordinal);
        var codes = source.Where(r => r.Error is null && IdentityRules.IsValidNationalId(r.Code) && !duplicates.Contains(r.Code))
            .Select(r => r.Code).ToArray();
        var targets = await data.Read<OfferingCohort>().Where(t => t.OfferingId == info.Offering.Id).Select(t => t.CohortId).ToArrayAsync(ct);
        var campusAdmin = (await access.Load(ct)).IsPlatformSuperAdmin;
        var candidates = codes.Length == 0 ? [] : await (from account in data.Read<ApplicationUser>()
                                join profile in data.Read<StudentProfile>() on account.Id equals profile.Id
                                join record in data.Read<StudyRecord>() on profile.Id equals record.StudentId
                                join cohort in access.Cohorts() on record.CohortId equals cohort.Id
                                where codes.Contains(account.NationalId) && account.IsActive && (campusAdmin || !account.IsPlatformSuperAdmin) &&
                                      profile.Active && record.EndedUtc == null && cohort.Active
                                select new { account.NationalId, account.DisplayName, record, cohort }).ToArrayAsync(ct);
        // Scope and audience checks precede name/status disclosure even for valid input IDs.
        var eligible = candidates.Where(c => LmsAccess.IsDiscoverable(info, new StudyInfo(c.record, c.cohort), targets, now) &&
            (view == "teacher" || access.CanAddRosterStudent(c.cohort, workbook)))
            .ToDictionary(c => c.NationalId, StringComparer.Ordinal);
        var students = eligible.Values.Select(c => c.record.StudentId).ToArray();
        var prior = students.Length == 0 ? [] : await (from enrollment in data.Read<Enrollment>()
                           join record in data.Read<StudyRecord>() on enrollment.StudyRecordId equals record.Id
                           where enrollment.OfferingId == info.Offering.Id && students.Contains(record.StudentId)
                           select new { record.StudentId, enrollment.StudyRecordId, enrollment.Status }).ToArrayAsync(ct);
        var byStudent = prior.ToLookup(e => e.StudentId);
        var results = new List<RosterEnrollmentRow>(source.Length);
        var ready = new List<Planned>(source.Length);
        foreach (var row in source)
        {
            var mask = row.Code.Length == 10 && row.Code.All(char.IsAsciiDigit) ? "•••••••" + row.Code[^3..] : "—";
            var error = row.Error ?? (!IdentityRules.IsValidNationalId(row.Code) ? "کد ملی معتبر نیست."
                : duplicates.Contains(row.Code) ? "این کد ملی در فایل تکرار شده است." : null);
            if (error is not null || !eligible.TryGetValue(row.Code, out var student))
            {
                results.Add(new(row.Line, mask, null, RosterEnrollmentState.Rejected, error ?? "دانشجوی واجد شرایط در محدودهٔ این ارائه پیدا نشد."));
                continue;
            }

            var name = IdentityRules.NormalizeDigits(student.DisplayName).Contains(row.Code, StringComparison.Ordinal)
                ? null : student.DisplayName;
            var history = byStudent[student.record.StudentId];
            if (history.Any(e => e.StudyRecordId == student.record.Id && e.Status == EnrollmentStatus.Active))
                results.Add(new(row.Line, mask, name, RosterEnrollmentState.AlreadyEnrolled));
            else if (history.Any())
                results.Add(new(row.Line, mask, name, RosterEnrollmentState.PriorEnrollment,
                    "سابقهٔ ثبت‌نام وجود دارد؛ ثبت‌نام قبلی احیا یا دوباره ایجاد نمی‌شود."));
            else
            {
                ready.Add(new(row.Line, student.record.StudentId, student.record.Id));
                results.Add(new(row.Line, mask, name, RosterEnrollmentState.Ready));
            }
        }
        return new(results.ToArray(), ready.ToArray());
    }

    private string Proof(OfferingInfo info, string view, Guid? workbook, SourceRow[] source, Planned[] ready, long expiry)
    {
        var hash = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            Actor = access.ActorId, Offering = info.Offering.Id, View = view,
            Revision = info.Offering.Revision, Open = info.Term.EnrollOpensUtc, Close = info.Term.EnrollClosesUtc,
            Workbook = workbook, Source = source, Ready = ready
        }));
        return expiry.ToString(CultureInfo.InvariantCulture) + "." + Convert.ToHexString(hash);
    }

    private string OpenProof(string token)
    {
        try { return _confirmation.Unprotect(token); }
        catch (Exception error) when (error is CryptographicException or FormatException)
        { throw LmsError.Conflict("تأیید پیش‌نمایش معتبر نیست؛ دوباره پیش‌نمایش بگیرید."); }
    }

    private static bool TryGetExpiry(string supplied, DateTimeOffset now, out long expires)
    {
        expires = 0;
        var dot = supplied.IndexOf('.');
        return dot > 0 && long.TryParse(supplied.AsSpan(0, dot), NumberStyles.None, CultureInfo.InvariantCulture, out expires) &&
            now.ToUnixTimeSeconds() < expires;
    }

    private bool Matches(string supplied, OfferingInfo info, string view, Guid? workbook, SourceRow[] source, Planned[] ready, long expires)
        => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied),
            Encoding.UTF8.GetBytes(Proof(info, view, workbook, source, ready, expires)));
}
