using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ReusableAccess.Application.Academics;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class CourseSyllabi(LmsData data, LmsAccess access, LmsFiles files) : ICourseSyllabi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private IQueryable<CourseSyllabusVersion> Rows(Guid course) => data.Read<CourseSyllabusVersion>().Where(v => v.CourseId == course);
    private static SyllabusVersionInfo Info(CourseSyllabusVersion row) => new(row.Id, row.Number, row.CreatedUtc, row.PublishedUtc);
    internal static SyllabusView View(CourseSyllabusVersion row) => new(Info(row), JsonSerializer.Deserialize<SyllabusDocument>(row.DocumentJson, Json)
        ?? throw LmsError.Conflict("ساختار نسخه قابل خواندن نیست."));

    internal static Task<CourseSyllabusVersion?> LatestPublished(LmsData data, Guid course, CancellationToken ct) =>
        data.Read<CourseSyllabusVersion>().Where(x => x.CourseId == course && x.PublishedUtc != null)
            .OrderByDescending(x => x.Number).FirstOrDefaultAsync(ct);

    internal static async Task<CatalogCourse> Demand(LmsData data, LmsAccess access, Guid id, string permission, bool writable, CancellationToken ct)
    {
        await access.AsEducation(permission, ct);
        var course = await data.Read<CatalogCourse>().SingleOrDefaultAsync(c => c.Id == id, ct) ?? throw LmsError.Missing();
        access.DemandScope(permission, course.FacultyId, course.MajorId);
        if (writable && !course.Active) throw LmsError.Conflict("درس بایگانی شده است.");
        data.Resource(id);
        return course;
    }
    private async Task<SyllabusPreview> Read(CatalogCourse course, Guid media, CancellationToken ct)
    {
        var min = data.Now.AddHours(-24);
        var asset = await data.Read<Media>().SingleOrDefaultAsync(m => m.Id == media && m.OwnerId == access.ActorId &&
            m.TargetId == course.Id && m.Purpose == MediaPurpose.CourseSyllabusExcel && m.Extension == ".xlsx" &&
            m.Bytes > 0 && m.Bytes <= UploadLimits.RosterBytes && m.CreatedUtc >= min, ct)
            ?? throw LmsError.Missing();
        try
        {
            await using var stream = files.Open(asset);
            return CourseSyllabusWorkbook.Read(stream, course.Code, ct);
        }
        catch (UseCaseException e) when (e.StatusCode == 400) { return new(null, [new("فایل", 0, e.Message)]); }
        catch (IOException) { throw LmsError.Conflict("خواندن فایل موقت ممکن نبود؛ دوباره بارگذاری کنید."); }
    }
    public async Task<SyllabusManagement> Manage(Guid course, int page, CancellationToken ct)
    {
        var row = await Demand(data, access, course, LmsPermissions.CatalogRead, false, ct);
        var canImport = row.Active && access.AdminIn(LmsPermissions.Import, row.FacultyId, row.MajorId);
        var canPublish = row.Active && access.AdminIn(LmsPermissions.CatalogWrite, row.FacultyId, row.MajorId);
        var latest = await Rows(course).Where(x => x.PublishedUtc != null).MaxAsync(x => (int?)x.Number, ct);
        var versions = await Rows(course).OrderByDescending(x => x.Number).Skip((Math.Clamp(page, 1, 1_000_000) - 1) * 25).Take(25)
            .Select(x => new SyllabusVersionInfo(x.Id, x.Number, x.CreatedUtc, x.PublishedUtc)).ToArrayAsync(ct);
        return new(row.Title, row.Code, canImport, canPublish, latest, versions);
    }
    public async Task<SyllabusView> Version(Guid course, Guid version, CancellationToken ct)
    {
        await Demand(data, access, course, LmsPermissions.CatalogRead, false, ct);
        return View(await Rows(course).SingleOrDefaultAsync(v => v.Id == version, ct) ?? throw LmsError.Missing());
    }
    public async Task<SyllabusPreview> Preview(Guid course, Guid media, CancellationToken ct) =>
        await Read(await Demand(data, access, course, LmsPermissions.Import, true, ct), media, ct);

    public async Task<SyllabusVersionInfo> Stage(Guid course, Guid media, CancellationToken ct)
    {
        var initial = await Demand(data, access, course, LmsPermissions.Import, true, ct);
        // Parse outside DB transaction; persist only server-parsed content from private, immutable staged media.
        var parsed = await Read(initial, media, ct);
        if (parsed.Document is not { } doc) throw LmsError.Invalid("اکسل معتبر نیست؛ خطاهای پیش‌نمایش را اصلاح کنید.");
        var json = JsonSerializer.Serialize(doc, Json);
        if (json.Length > 2_000_000) throw LmsError.Invalid("محتوای ساختاریافته از سقف مجاز بزرگ‌تر است.");
        await using var tx = await data.Transaction(ct);
        await access.Reload(ct);
        var current = await Demand(data, access, course, LmsPermissions.Import, true, ct);
        if (current.Code != initial.Code) throw LmsError.Conflict("کد درس تغییر کرده؛ فایل را دوباره بررسی کنید.");
        var prior = await Rows(course).SingleOrDefaultAsync(v => v.SourceUploadId == media, ct);
        if (prior is not null) return Info(prior);
        var number = checked((await Rows(course).MaxAsync(v => (int?)v.Number, ct) ?? 0) + 1);
        var row = new CourseSyllabusVersion { CourseId = course, Number = number, SourceUploadId = media,
            SchemaVersion = doc.Schema, DocumentJson = json, CreatedBy = access.ActorId, CreatedUtc = data.Now };
        data.Db.Add(row);
        return await data.Finish(tx, Info(row), row.Id, ct);
    }
    public async Task<SyllabusVersionInfo> Publish(Guid course, Guid version, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        var catalog = await Demand(data, access, course, LmsPermissions.CatalogWrite, true, ct);
        var row = await data.Db.Set<CourseSyllabusVersion>().SingleOrDefaultAsync(v => v.CourseId == course && v.Id == version, ct) ?? throw LmsError.Missing();
        if (row.PublishedUtc != null) return Info(row);
        if (View(row).Document.Metadata.Code != catalog.Code) throw LmsError.Conflict("کد درس پس از ورود تغییر کرده است؛ نسخه‌ای با فایل معتبر ثبت کنید.");
        if (await Rows(course).AnyAsync(v => v.PublishedUtc != null && v.Number > row.Number, ct))
            throw LmsError.Conflict("نسخهٔ جدیدتری منتشر شده است؛ این نسخه جایگزین آن نمی‌شود.");
        row.PublishedUtc = data.Now;
        row.PublishedBy = access.ActorId;
        return await data.Finish(tx, Info(row), row.Id, ct);
    }
    public async Task<SyllabusPublished> ForOffering(Guid offering, string view, CancellationToken ct)
    {
        var info = await access.Offering(offering, ct);
        if (view is "teacher" or "preview") await access.AsTeaching(info, LmsPermissions.Teach, ct);
        else if (view == "student")
        {
            await access.AsStudent(LmsPermissions.Learn, ct);
            var own = await access.OwnEnrollment(offering, ct);
            var study = await access.ActiveStudy(ct);
            if (!LmsAccess.CanReadActivities(info, own, study, data.Now))
            {
                if (!info.Offering.Active || AcademicRules.IsClosed(info.Term, data.Now) || !LmsAccess.IsCurrentEnrollment(own, study))
                    throw LmsError.Missing();
                // Enrolled students may read the official syllabus before term start, unlike teaching materials.
            }
        }
        else throw LmsError.Missing();
        var row = await LatestPublished(data, info.Course.Id, ct);
        return new(row is null ? null : View(row));
    }
}
