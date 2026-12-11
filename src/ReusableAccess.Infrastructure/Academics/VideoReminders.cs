using Microsoft.EntityFrameworkCore;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class VideoReminders(LmsData data, LmsAccess access, LearningAccess readers, ILearningQueries queries) : IVideoReminders
{
    private IQueryable<VideoReminder> Mine(Guid offering) => data.Read<VideoReminder>().Where(x => x.OfferingId == offering && x.OwnerId == access.ActorId);
    internal static VideoRange Range(VideoReminder r) => new(r.LessonId, r.MaterialKey, r.FileId, r.StartSecond, r.EndSecond);
    internal static bool ValidRange(VideoRange? range) => range is { StartSecond: >= 0, EndSecond: <= 86400 } &&
        range.EndSecond > range.StartSecond && range.LessonId != Guid.Empty && range.MaterialKey != Guid.Empty && range.FileId != Guid.Empty;
    internal static async Task<LearningReadMaterial> DemandVideo(ILearningQueries queries, Guid offering, VideoRange range, CancellationToken ct)
    {
        if (!ValidRange(range)) throw LmsError.Invalid("بازهٔ ویدئو معتبر نیست.");
        var video = await queries.Material(offering, "student", range.LessonId, range.MaterialKey, ct);
        if (video.Material.Kind != LearningKind.Video || video.FileId != range.FileId)
            throw LmsError.Conflict("نسخهٔ ویدئو تغییر کرده یا دیگر در دسترس نیست.");
        return video;
    }
    public async Task<VideoReminderRow[]> List(Guid offering, CancellationToken ct)
    {
        await DemandRead(offering, ct);
        return (await Mine(offering).OrderByDescending(x => x.CreatedUtc).ThenBy(x => x.Id).Take(200).ToArrayAsync(ct))
            .Select(x => new VideoReminderRow(x.Id, Range(x), x.Note, x.Title)).ToArray();
    }
    public async Task<VideoReminderRow> Save(Guid offering, VideoReminderInput input, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        if (!await DemandRead(offering, ct)) throw LmsError.Denied();
        var video = await DemandVideo(queries, offering, input.Range, ct);
        if (await Mine(offering).CountAsync(ct) >= 200) throw LmsError.Conflict("ابتدا یکی از یادآورهای قبلی را حذف کنید.");
        var r = input.Range;
        var row = new VideoReminder { OfferingId = offering, OwnerId = access.ActorId, LessonId = r.LessonId, MaterialKey = r.MaterialKey,
            FileId = r.FileId, StartSecond = r.StartSecond, EndSecond = r.EndSecond, Title = video.Material.Title,
            Note = LmsError.Text(input.Note, 1000, true), CreatedUtc = data.Now };
        data.Db.Add(row);
        return await data.Finish(tx, new VideoReminderRow(row.Id, r, row.Note, row.Title), offering, ct);
    }
    public async Task<bool> Remove(Guid offering, Guid id, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        await access.AsStudent(LmsPermissions.Learn, ct);
        // Owners can clean up their own records even after losing access to the media.
        var row = await Mine(offering).SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw LmsError.Missing();
        data.Db.Remove(row);
        return await data.Finish(tx, true, offering, ct);
    }
    private async Task<bool> DemandRead(Guid offering, CancellationToken ct)
    {
        var context = await readers.Read(offering, "student", ct);
        if (!context.Visible || context.Enrollment is null) throw LmsError.Missing();
        return !AcademicRules.IsClosed(context.Info.Term, data.Now);
    }
}
