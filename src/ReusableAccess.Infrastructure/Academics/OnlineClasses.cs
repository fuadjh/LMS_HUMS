using System.Globalization;
using System.Security.Cryptography;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReusableAccess.Application.Academics;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure.Identity;
using static ReusableAccess.Infrastructure.Academics.BigBlueButtonClient;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class OnlineClasses(LmsData data, LmsAccess access, BigBlueButtonClient bbb, IDataProtectionProvider protection) : IOnlineClasses
{
    private const string Full = "ظرفیت کلاس در این ساعت پر است.";
    private const string CapacityName = "LMS:BBB:GlobalCapacity:v1";
    private const int PageSize = 25;
    private readonly IDataProtector _keys = protection.CreateProtector("LMS.BigBlueButton.Secret.v1");
    private DbSet<OnlineClass> Sessions => data.Db.Set<OnlineClass>();
    private DbSet<OnlineClassSettings> Config => data.Db.Set<OnlineClassSettings>();
    private static string Meeting(OnlineClass x) => "hums-lms-" + x.Id.ToString("N");
    private static string UserKey(OnlineClass x, string secret, char kind, Guid id) => $"lms-{kind}-" + Token(secret, $"{Meeting(x)}:{kind}:{id:N}")[..32];
    private static string Mod(OnlineClass x, string secret) => Token(secret, "moderator:" + Meeting(x));
    private static string Viewer(OnlineClass x, string secret) => Token(secret, "viewer:" + Meeting(x));
    private static string Limit(string text, int max) => text.Length <= max ? text : text[..(char.IsHighSurrogate(text[max - 1]) ? max - 1 : max)];
    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static IEnumerable<XElement> Meetings(XElement result) => result.Element("meetings")?.Elements("meeting") ??
        (Text(result, "messageKey") == "noMeetings" ? Array.Empty<XElement>() : throw Unavailable());
    private static long Connected(IEnumerable<XElement> meetings) => meetings.Sum(m =>
        int.TryParse(Text(m, "participantCount"), NumberStyles.None, CultureInfo.InvariantCulture, out var count) ? (long)count : throw Unavailable());
    private static IEnumerable<XElement> People(XElement meeting) => meeting.Element("attendees")?.Elements("attendee") ?? [];
    private static bool HasEnded(XElement meeting) => Yes(meeting, "hasBeenForciblyEnded") || (long.TryParse(Text(meeting, "endTime"), NumberStyles.None, CultureInfo.InvariantCulture, out var end) && end > 0);
    private static bool IsObserver(string id) => id.StartsWith("lms-a-", StringComparison.Ordinal);
    private static bool IsKnownKey(string id) => id.Length == 38 && (id.StartsWith("lms-s-", StringComparison.Ordinal) || id.StartsWith("lms-t-", StringComparison.Ordinal)) && id.AsSpan(6).ToString().All(char.IsAsciiHexDigit);
    private static string[] Attendance(OnlineClass session) => session.Attendees.Split(';', StringSplitOptions.RemoveEmptyEntries);

    private async Task<IDbContextTransaction> Locked(CancellationToken ct)
    {
        var tx = await data.Db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        try
        {
            await data.Db.Database.ExecuteSqlInterpolatedAsync($"""
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock @Resource={CapacityName}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=5000;
                IF @result < 0 THROW 51092, 'Online class lock unavailable', 1;
                """, ct);
            return tx;
        }
        catch (Microsoft.Data.SqlClient.SqlException e) when (e.Number == 51092)
        { await tx.DisposeAsync(); throw LmsError.Conflict("درخواست دیگری در حال بررسی است؛ دوباره تلاش کنید."); }
        catch { await tx.DisposeAsync(); throw; }
    }
    private Task<OnlineClassSettings?> ReadConfig(CancellationToken ct) => data.Read<OnlineClassSettings>().SingleOrDefaultAsync(x => x.Id == 1, ct);
    private async Task<OnlineClassSettings> Required(CancellationToken ct) => await ReadConfig(ct) ??
        throw new UseCaseException(503, "سرویس کلاس آنلاین هنوز پیکربندی نشده است.");
    private string Key(OnlineClassSettings s)
    {
        try { return _keys.Unprotect(s.ProtectedSecret); }
        catch (CryptographicException) { throw Unavailable(); }
    }
    private OnlineSettings SettingsRow(OnlineClassSettings? s, int? load = null) => new(s?.Url ?? DefaultUrl,
        s is not null, s?.Capacity ?? 100, s?.RetentionDays ?? 30, bbb.ProtectedPlayback, load);
    public async Task<OnlineSettings> Settings(CancellationToken ct)
    { await access.AsPlatform(ct); return SettingsRow(await ReadConfig(ct)); }
    public async Task<OnlineSettings> SaveSettings(OnlineSettingsEdit edit, CancellationToken ct)
    {
        await access.AsPlatform(ct);
        var url = bbb.Validate(edit.Url ?? "");
        var newSecret = (edit.Secret ?? "").Trim();
        if (newSecret.Length > 512 || newSecret.Any(char.IsControl) || edit.Capacity is < 1 or > 10000 || edit.RetentionDays is < 1 or > 3650)
            throw LmsError.Invalid("ظرفیت ۱ تا ۱۰٬۰۰۰ و نگهداری ۱ تا ۳٬۶۵۰ روز است؛ قالب کلید نیز باید معتبر باشد.");
        await using var tx = await Locked(ct);
        var row = await Config.SingleOrDefaultAsync(x => x.Id == 1, ct);
        if (row is null && newSecret.Length == 0) throw LmsError.Invalid("کلید محرمانه را وارد کنید.");
        if (row is not null && await Sessions.AnyAsync(x => x.EndedUtc == null, ct) && (row.Url != url || newSecret.Length != 0))
            throw LmsError.Conflict("تا پایان یا لغو جلسات رزروشده، تغییر آدرس یا کلید مجاز نیست.");
        if (row is not null && row.Url != url && await Sessions.AnyAsync(x => x.ServerUrl == row.Url && x.NextRecordingCheckUtc != null, ct))
            throw LmsError.Conflict("ابتدا نگهداری و تعیین تکلیف ضبط‌های سرور قبلی را با زیرساخت هماهنگ کنید.");
        if (row is null) { row = new OnlineClassSettings { Id = 1 }; Config.Add(row); }
        if (row.Url.Length != 0 && row.Url != url && newSecret.Length == 0) throw LmsError.Invalid("برای سرور جدید کلید آن را وارد کنید.");
        if (newSecret.Length != 0) row.ProtectedSecret = _keys.Protect(newSecret);
        row.Url = url; row.Capacity = edit.Capacity; row.RetentionDays = edit.RetentionDays;
        var response = await bbb.Call(row.Url, Key(row), "getMeetings", ct);
        var load = Connected(Meetings(response).Where(m => !HasEnded(m)));
        return await data.Finish(tx, SettingsRow(row, (int)Math.Min(load, int.MaxValue)), null, ct);
    }
    public async Task<OnlineSettings> Test(CancellationToken ct)
    {
        await access.AsPlatform(ct);
        var row = await Required(ct);
        var meetings = await bbb.Call(row.Url, Key(row), "getMeetings", ct);
        var total = Connected(Meetings(meetings).Where(m => !HasEnded(m)));
        return SettingsRow(row, (int)Math.Min(total, int.MaxValue));
    }

    private async Task<OfferingInfo> Authorize(Guid id, string view, bool live, CancellationToken ct)
    {
        var info = await access.Offering(id, ct);
        switch (view)
        {
            case "teacher": await access.AsTeaching(info, LmsPermissions.Teach, ct); break;
            case "student":
                await access.AsStudent(LmsPermissions.Learn, ct);
                if (live) await access.ActiveEnrollment(id, ct);
                else if (!LmsAccess.CanReadActivities(info, await access.OwnEnrollment(id, ct), await access.ActiveStudy(ct), data.Now)) throw LmsError.Missing();
                break;
            case "admin":
                await access.AsEducation(LmsPermissions.Assign, ct);
                if (!access.CanAdminOffering(LmsPermissions.Assign, info)) throw LmsError.Missing();
                break;
            default: throw LmsError.Missing();
        }
        if (live && !CanHold(info)) throw LmsError.Conflict("کلاس زنده فقط برای ارائهٔ فعال و پس از آغاز نیم‌سال باز است.");
        return info;
    }
    private bool CanHold(OfferingInfo info) => info.Course.Active && AcademicRules.CanReadOfferingActivities(data.Now, info.Offering, info.Term) && !AcademicRules.IsClosed(info.Term, data.Now);
    private IQueryable<Guid> Students(Guid offering) => (from e in data.Read<Enrollment>()
        join s in data.Read<StudyRecord>() on e.StudyRecordId equals s.Id
        where e.OfferingId == offering && e.Status == EnrollmentStatus.Active && s.EndedUtc == null select s.StudentId).Distinct();
    private async Task<Guid[]> Teachers(OfferingInfo info, CancellationToken ct)
    {
        var co = await data.Read<CoTeacher>().Where(x => x.OfferingId == info.Offering.Id && x.Active).Select(x => x.InstructorId).ToArrayAsync(ct);
        return co.Append(info.Offering.LeadId).Distinct().ToArray();
    }
    private OnlineClassRow Row(OnlineClass x, string view, bool enabled, OnlineClassSettings? settings)
    {
        var fresh = x.ObservedUtc is { } t && data.Now - t <= TimeSpan.FromSeconds(65);
        var live = x.EndedUtc is null && !x.EndRequested;
        var expired = x.EndedUtc is { } end && settings is not null && data.Now >= end.AddDays(settings.RetentionDays);
        var play = x.EndedUtc != null && !expired && bbb.PlaybackAllowed(x.ServerUrl, x.RecordingUrl);
        var recording = x.Cancelled || x.EndedUtc == null ? "none" : expired ? "expired" : x.RecordingUrl is not null
            ? play ? "ready" : "protected" : x.NextRecordingCheckUtc != null ? "processing" : "none";
        return new(x.Id, x.ClassName, x.TeacherName, x.Reserved, x.Present, Attendance(x).Length, x.RequestedUtc, x.StartedUtc, x.EndedUtc, x.ObservedUtc,
            x.Cancelled ? "cancelled" : x.EndedUtc is not null ? "ended" : x.EndRequested ? "ending" : x.StartedUtc is null ? "waiting" : !fresh ? "stale" : x.TeacherPresent ? "live" : "away",
            recording, enabled && live && (view == "teacher" || fresh && (view == "admin" ? x.StartedUtc != null : x.TeacherPresent)), live && view == "teacher", play && (view is "teacher" or "student"));
    }
    public async Task<OnlineClassPanel> Panel(Guid offering, string view, CancellationToken ct)
    {
        if (view is not ("teacher" or "student")) throw LmsError.Missing();
        var info = await Authorize(offering, view, false, ct);
        var s = await ReadConfig(ct);
        var ready = CanHold(info) && s is not null;
        var list = await data.Read<OnlineClass>().Where(x => x.OfferingId == offering && (view == "teacher" || !x.Cancelled))
            .OrderBy(x => x.EndedUtc != null).ThenByDescending(x => x.RequestedUtc).Take(40).ToArrayAsync(ct);
        return new(ready && view == "teacher" && !list.Any(x => x.EndedUtc == null), list.Select(x => Row(x, view, ready, s)).ToArray());
    }
    public async Task<OnlineClassFilters> Filters(CancellationToken ct)
    {
        await access.AsEducation(LmsPermissions.Assign, ct);
        var faculties = await data.Read<Faculty>().OrderBy(x => x.Title).ToArrayAsync(ct);
        var majors = await data.Read<Major>().OrderBy(x => x.Title).ToArrayAsync(ct);
        return new(faculties.Where(x => access.AdminIn(LmsPermissions.Assign, x.Id, null, true)).Select(x => new CatalogRow(x.Id, x.Title)).ToArray(),
            majors.Where(x => access.AdminIn(LmsPermissions.Assign, x.FacultyId, x.Id)).Select(x => new CatalogRow(x.Id, x.Title, ParentId: x.FacultyId)).ToArray());
    }
    public async Task<LmsTableSlice<OnlineClassRow>> Dashboard(bool past, Guid? faculty, Guid? major, int page, CancellationToken ct)
    {
        await access.AsEducation(LmsPermissions.Assign, ct);
        var platform = (await access.Load(ct)).IsPlatformSuperAdmin;
        var allowed = access.EducationScopes(LmsPermissions.Assign);
        var q = from x in data.Read<OnlineClass>() join o in data.Read<Offering>() on x.OfferingId equals o.Id
                join c in data.Read<CatalogCourse>() on o.CourseId equals c.Id
                where (past ? x.EndedUtc != null && !x.Cancelled : x.EndedUtc == null) &&
                (faculty == null || c.FacultyId == faculty) && (major == null || o.OwnerMajorId == major || c.MajorId == major ||
                    (from oc in data.Read<OfferingCohort>() join coh in data.Read<Cohort>() on oc.CohortId equals coh.Id
                     join p in data.Read<AcademicProgram>() on coh.ProgramId equals p.Id where oc.OfferingId == o.Id && p.MajorId == major select oc.Id).Any()) &&
                (platform || o.Audience != OfferingAudience.General && (allowed.Faculties.Contains(c.FacultyId) || o.OwnerMajorId.HasValue && allowed.Majors.Contains(o.OwnerMajorId.Value)))
                select x;
        var total = await q.CountAsync(ct);
        var actual = Math.Clamp(page, 1, Math.Max(1, (int)((total + (long)PageSize - 1) / PageSize)));
        var rows = await q.OrderByDescending(x => x.RequestedUtc).ThenBy(x => x.Id).Skip((actual - 1) * PageSize).Take(PageSize).ToArrayAsync(ct);
        var settings = await ReadConfig(ct);
        return new(rows.Select(x => Row(x, "admin", settings is not null, settings)).ToArray(), total, actual, PageSize);
    }

    public async Task<Guid> Request(Guid offering, CancellationToken ct)
    {
        await Authorize(offering, "teacher", true, ct);
        await using var tx = await Locked(ct);
        var info = await Authorize(offering, "teacher", true, ct);
        var existing = await Sessions.FirstOrDefaultAsync(x => x.OfferingId == offering && x.EndedUtc == null, ct);
        if (existing is not null) return existing.Id;
        var s = await Required(ct);
        var secret = Key(s);
        var current = Meetings(await bbb.Call(s.Url, secret, "getMeetings", ct)).Where(x => !HasEnded(x)).ToArray();
        var active = await data.Read<OnlineClass>().Where(x => x.EndedUtc == null && x.ServerUrl == s.Url).ToArrayAsync(ct);
        var ids = active.Select(Meeting).ToHashSet(StringComparer.Ordinal);
        var external = Connected(current.Where(x => !ids.Contains(Text(x, "meetingID"))));
        var seats = checked(await Students(offering).CountAsync(ct) + (await Teachers(info, ct)).Length + 1);
        if (!OnlineCapacity.Fits(s.Capacity, external, active.Sum(x => (long)x.Reserved), seats)) throw LmsError.Conflict(Full);
        var cohorts = await (from oc in data.Read<OfferingCohort>() join c in access.Cohorts() on oc.CohortId equals c.Id
                             where oc.OfferingId == offering orderby c.Label select c.Label).Take(9).ToArrayAsync(ct);
        if (cohorts.Length == 0)
            cohorts = await (from e in data.Read<Enrollment>() join sr in data.Read<StudyRecord>() on e.StudyRecordId equals sr.Id
                             join c in access.Cohorts() on sr.CohortId equals c.Id where e.OfferingId == offering && e.Status == EnrollmentStatus.Active && sr.EndedUtc == null
                             select c.Label).Distinct().OrderBy(x => x).Take(9).ToArrayAsync(ct);
        var majorId = info.Offering.OwnerMajorId ?? info.Course.MajorId;
        var major = majorId == null ? null : await data.Read<Major>().Where(x => x.Id == majorId).Select(x => x.Title).FirstOrDefaultAsync(ct);
        var actor = await access.Load(ct);
        var row = new OnlineClass { OfferingId = offering, RequestedBy = access.ActorId, ServerUrl = s.Url, Reserved = seats, RecordingEnabled = bbb.ProtectedPlayback,
            RequestedUtc = data.Now, TeacherName = Limit(actor.DisplayName, 200),
            ClassName = Limit($"{info.Course.Title} · {major ?? "چندرشته‌ای"} · {(cohorts.Length == 0 ? "بدون ورودی مشخص" : string.Join("، ", cohorts.Take(8)) + (cohorts.Length > 8 ? " و سایر ورودی‌ها" : ""))} · گروه {info.Offering.GroupCode}", 500) };
        Sessions.Add(row);
        return await data.Finish(tx, row.Id, row.Id, ct);
    }

    public async Task<Guid> End(Guid id, CancellationToken ct)
    {
        var read = await data.Read<OnlineClass>().SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw LmsError.Missing();
        await Authorize(read.OfferingId, "teacher", false, ct);
        await using var tx = await Locked(ct);
        var row = await data.Find<OnlineClass>(id, ct);
        await Authorize(row.OfferingId, "teacher", false, ct);
        if (row.EndedUtc == null) row.EndRequested = true; // Worker retries; never releases capacity on an unconfirmed end.
        return await data.Finish(tx, id, id, ct);
    }
    public async Task<OnlineClassLink> Join(Guid id, string view, CancellationToken ct)
    {
        var read = await data.Read<OnlineClass>().SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw LmsError.Missing();
        await Authorize(read.OfferingId, view, true, ct);
        await using var tx = await Locked(ct);
        var row = await data.Find<OnlineClass>(id, ct);
        var info = await Authorize(row.OfferingId, view, true, ct);
        if (row.EndedUtc != null || row.EndRequested || row.StartedUtc == null && row.RequestedUtc.AddMinutes(10) <= data.Now)
            throw LmsError.Conflict("این جلسه پایان یافته، در حال پایان یا رزرو آن منقضی شده است.");
        var settings = await Required(ct);
        if (settings.Url != row.ServerUrl) throw Unavailable();
        var secret = Key(settings); var mid = Meeting(row);
        var rooms = Meetings(await bbb.Call(row.ServerUrl, secret, "getMeetings", ct)).Where(x => !HasEnded(x)).ToArray();
        var meeting = rooms.FirstOrDefault(x => Text(x, "meetingID") == mid);
        var kind = view == "teacher" ? 't' : view == "admin" ? 'a' : 's';
        var userId = UserKey(row, secret, kind, access.ActorId);
        if (meeting is null)
        {
            if (kind != 't' || row.RemoteSeen || row.StartedUtc != null) throw LmsError.Conflict("جلسه هنوز آغاز نشده یا دیگر در BBB فعال نیست.");
        }
        else
        {
            meeting = await bbb.Call(row.ServerUrl, secret, "getMeetingInfo", ct, ("meetingID", mid));
            if (HasEnded(meeting)) throw LmsError.Conflict("این جلسه پایان یافته است.");
            if (kind != 't' && !await TeacherIsPresent(row, meeting, secret, info, ct))
                throw LmsError.Conflict("در انتظار ورود استاد به کلاس.");
            if (kind == 'a' && People(meeting).Any(p => IsObserver(Text(p, "userID")) && Text(p, "userID") != userId))
                throw LmsError.Conflict("یک ناظر دیگر در کلاس حاضر است.");
        }
        // A shared BBB can change between admission and join. Refuse extra entry at the observed global ceiling.
        if (Connected(rooms) >= settings.Capacity &&
            (meeting is null || !People(meeting).Any(p => Text(p, "userID") == userId))) throw LmsError.Conflict(Full);
        if (meeting is null)
        {
            meeting = await bbb.Call(row.ServerUrl, secret, "create", ct, ("meetingID", mid), ("name", Limit(row.ClassName, 64)),
                ("moderatorPW", Mod(row, secret)), ("attendeePW", Viewer(row, secret)), ("maxParticipants", Int(row.Reserved)),
                ("record", row.RecordingEnabled && bbb.ProtectedPlayback ? "true" : "false"), ("autoStartRecording", "false"), ("allowStartStopRecording", "true"),
                ("endWhenNoModerator", "false"), ("meetingExpireIfNoUserJoinedInMinutes", "10"),
                ("meetingExpireWhenLastUserLeftInMinutes", "5"), ("allowRequestsWithoutSession", "false"), ("guestPolicy", "ALWAYS_ACCEPT"));
        }
        var createTime = Text(meeting, "createTime");
        if (!long.TryParse(createTime, NumberStyles.None, CultureInfo.InvariantCulture, out _)) throw Unavailable();
        var name = (await access.Load(ct)).DisplayName;
        var joined = await bbb.Call(row.ServerUrl, secret, "join", ct, ("meetingID", mid), ("createTime", createTime), ("fullName", Limit(string.IsNullOrWhiteSpace(name) ? "کاربر دانشگاه" : name, 100)),
            ("userID", userId), ("role", kind == 't' ? "MODERATOR" : "VIEWER"), ("password", kind == 't' ? Mod(row, secret) : Viewer(row, secret)), ("redirect", "false"), ("excludeFromDashboard", kind == 'a' ? "true" : "false"));
        var url = Text(joined, "url");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var target) || target.UserInfo.Length != 0 ||
            !target.GetLeftPart(UriPartial.Authority).Equals(new Uri(row.ServerUrl).GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase) ||
            !(target.AbsolutePath.StartsWith("/html5client/", StringComparison.Ordinal) || target.AbsolutePath.StartsWith("/client/", StringComparison.Ordinal))) throw Unavailable();
        row.RemoteSeen = true;
        return await data.Finish(tx, new OnlineClassLink(url), id, ct);
    }
    public async Task<OnlineClassLink> Watch(Guid id, string view, CancellationToken ct)
    {
        if (view is not ("teacher" or "student")) throw LmsError.Missing();
        var row = await data.Read<OnlineClass>().SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw LmsError.Missing();
        await Authorize(row.OfferingId, view, false, ct);
        var settings = await Required(ct);
        if (row.EndedUtc is not { } ended || data.Now >= ended.AddDays(settings.RetentionDays) || !bbb.PlaybackAllowed(row.ServerUrl, row.RecordingUrl))
            throw LmsError.Missing();
        return new(row.RecordingUrl!);
    }

    private async Task<bool> TeacherIsPresent(OnlineClass row, XElement meeting, string secret, OfferingInfo info, CancellationToken ct)
    {
        var valid = (await Teachers(info, ct)).Select(t => UserKey(row, secret, 't', t)).ToHashSet(StringComparer.Ordinal);
        return People(meeting).Any(p => Text(p, "role").Equals("MODERATOR", StringComparison.OrdinalIgnoreCase) && valid.Contains(Text(p, "userID")));
    }
    private async Task Notify(OnlineClass row, string kind, string title, CancellationToken ct)
    {
        var teachers = await Teachers(await access.Offering(row.OfferingId, ct), ct);
        var ids = (await Students(row.OfferingId).ToArrayAsync(ct)).Concat(teachers).Distinct();
        var now = data.Now;
        data.Db.Set<Reminder>().AddRange(ids.Select(id => new Reminder { UserId = id, OfferingId = row.OfferingId,
            EventId = row.Id, Kind = kind, Title = Limit(title + row.ClassName, 180), CreatedUtc = now, DueUtc = now, SmsState = "NotRequested" }));
    }
    private void Close(OnlineClass row)
    {
        row.EndedUtc = data.Now; row.Present = 0; row.TeacherPresent = false; row.ObservedUtc = data.Now;
        row.Cancelled = row.StartedUtc is null;
        if (row.RemoteSeen && row.RecordingEnabled) row.NextRecordingCheckUtc = data.Now.AddMinutes(1);
    }
    internal async Task Refresh(CancellationToken ct)
    {
        await using var tx = await Locked(ct);
        var s = await ReadConfig(ct);
        if (s is null) return;
        var active = await Sessions.Where(x => x.ServerUrl == s.Url && x.EndedUtc == null).ToArrayAsync(ct);
        var now = data.Now;
        var recordings = await Sessions.Where(x => x.ServerUrl == s.Url && x.EndedUtc != null && x.NextRecordingCheckUtc <= now)
            .OrderBy(x => x.NextRecordingCheckUtc).Take(1).ToArrayAsync(ct);
        if (active.Length == 0 && recordings.Length == 0) return;
        var secret = Key(s);
        if (active.Length > 0)
        {
            var found = Meetings(await bbb.Call(s.Url, secret, "getMeetings", ct)).Where(x => !HasEnded(x))
                .GroupBy(x => Text(x, "meetingID")).ToDictionary(x => x.Key, x => x.First(), StringComparer.Ordinal);
            // Cap extra external calls per tick; on shared-server failure the last observed values stay visible as stale.
            var pendingEnd = false;
            var remainingDetails = 1;
            foreach (var row in active.OrderBy(x => x.RequestedUtc))
            {
                var expires = row.StartedUtc == null && row.RequestedUtc.AddMinutes(10) <= now;
                var mid = Meeting(row);
                if (!found.TryGetValue(mid, out var m))
                {
                    if (expires || row.EndRequested || row.RemoteSeen) Close(row);
                    continue;
                }
                row.RemoteSeen = true;
                row.Present = Number(m, "participantCount"); row.ObservedUtc = now;
                var info = await access.Offering(row.OfferingId, ct);
                if (row.Present > 0 && !People(m).Any() && remainingDetails > 0)
                {
                    remainingDetails--;
                    m = await bbb.Call(s.Url, secret, "getMeetingInfo", ct, ("meetingID", mid));
                }
                var teacher = await TeacherIsPresent(row, m, secret, info, ct);
                if (teacher && row.StartedUtc == null && !row.EndRequested && !expires)
                {
                    row.StartedUtc = now;
                    await Notify(row, "online-start", "کلاس آغاز شد: ", ct);
                }
                row.TeacherPresent = teacher;
                var seen = Attendance(row).Concat(People(m).Select(p => Text(p, "userID")).Where(IsKnownKey));
                row.Attendees = string.Join(";", seen.Distinct(StringComparer.Ordinal).Take(20000));
                if (!pendingEnd && (row.EndRequested || expires || !CanHold(info)))
                {
                    pendingEnd = true;
                    await bbb.Call(s.Url, secret, "end", ct, ("meetingID", mid), ("password", Mod(row, secret)));
                }
            }
        }
        await data.Save(ct);
        await tx.CommitAsync(ct);
        await tx.DisposeAsync();
        foreach (var r in recordings)
        {
            try { await RefreshRecording(r.Id, ct); }
            catch (UseCaseException) when (!ct.IsCancellationRequested)
            {
                data.Db.ChangeTracker.Clear();
                var retry = data.Now.AddMinutes(3);
                // Do not starve other recordings if one remote record cannot be processed.
                await Sessions.Where(x => x.Id == r.Id && x.NextRecordingCheckUtc == r.NextRecordingCheckUtc)
                    .ExecuteUpdateAsync(u => u.SetProperty(x => x.NextRecordingCheckUtc, (DateTimeOffset?)retry), ct);
                throw;
            }
        }
    }
    private async Task RefreshRecording(Guid id, CancellationToken ct)
    {
        // No follow-up DB transaction is opened on a context that still holds the previous transaction.
        data.Db.ChangeTracker.Clear();
        await using var tx = await Locked(ct);
        var row = await data.Find<OnlineClass>(id, ct);
        var settings = await Required(ct); var now = data.Now;
        if (row.ServerUrl != settings.Url || row.EndedUtc is not { } ended || row.NextRecordingCheckUtc is not { } next || next > now) return;
        var secret = Key(settings);
        var mid = Meeting(row);
        var response = await bbb.Call(row.ServerUrl, secret, "getRecordings", ct, ("meetingID", mid), ("state", "any"));
        var records = (response.Element("recordings")?.Elements("recording") ?? []).Where(x => Text(x, "meetingID") == mid).ToArray();
        var expired = now >= ended.AddDays(settings.RetentionDays);
        if (expired || !bbb.ProtectedPlayback || row.Cancelled)
        {
            row.RecordingUrl = null;
            var ids = records.Where(x => !new[] { "processing", "deleted", "deleting" }.Contains(Text(x, "state")))
                .Select(x => Text(x, "recordID")).Where(x => x.Length is >= 3 and <= 256 && x.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')).Take(20).ToArray();
            if (ids.Length != 0)
            {
                if (expired || row.Cancelled) await bbb.Call(row.ServerUrl, secret, "deleteRecordings", ct, ("recordID", string.Join(",", ids)));
                else await bbb.Call(row.ServerUrl, secret, "publishRecordings", ct, ("recordID", string.Join(",", ids)), ("publish", "false"));
            }
            row.NextRecordingCheckUtc = expired && ids.Length == 0 && !records.Any(x => Text(x, "state") is "processing" or "deleting")
                ? null : now.AddMinutes(30);
        }
        else
        {
            var url = records.Where(x => (Text(x, "state") is "published" or "unpublished" or "processed") || Yes(x, "published"))
                .SelectMany(x => x.Element("playback")?.Elements("format") ?? []).Select(x => Text(x, "url"))
                .FirstOrDefault(u => u.Length <= 2000 && bbb.PlaybackAllowed(row.ServerUrl, u));
            var pending = records.FirstOrDefault(x => (Text(x, "state") is "unpublished" or "processed") && !Yes(x, "published") &&
                (x.Element("playback")?.Elements("format") ?? []).Any(f => Text(f, "url") == url));
            if (pending is not null && url is not null)
            {
                var recordId = Text(pending, "recordID");
                if (recordId.Length is < 3 or > 256 || !recordId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')) throw Unavailable();
                await bbb.Call(row.ServerUrl, secret, "publishRecordings", ct, ("recordID", recordId), ("publish", "true"));
                url = null; // Expose only after BBB confirms publication on the next poll.
            }
            var first = url is not null && row.RecordingUrl is null && !await data.Read<Reminder>().AnyAsync(x => x.EventId == id && x.Kind == "online-recording", ct);
            row.RecordingUrl = url;
            if (first) await Notify(row, "online-recording", "ضبط کلاس آماده است: ", ct);
            row.NextRecordingCheckUtc = now.AddMinutes(url is not null ? 20 : now - ended > TimeSpan.FromHours(2) ? 30 : 1);
        }
        await data.Finish(tx, id, null, ct);
    }
}

internal sealed class OnlineClassWorker(IServiceScopeFactory scopes, ILogger<OnlineClassWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
        var retryReport = DateTimeOffset.MinValue;
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<OnlineClasses>().Refresh(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception)
            {
                if (DateTimeOffset.UtcNow < retryReport) continue;
                retryReport = DateTimeOffset.UtcNow.AddMinutes(2);
                log.LogWarning("Online classroom synchronization unavailable; check BBB connection and LMS schema. No provider details were logged.");
            }
        }
    }
}
