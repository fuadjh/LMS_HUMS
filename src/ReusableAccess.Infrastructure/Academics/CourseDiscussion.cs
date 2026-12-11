using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ReusableAccess.Application.Academics;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Infrastructure.Identity;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class CourseDiscussionAccess(LmsData data, LmsAccess access)
{
    internal async Task<bool> IsLead(Guid offering, string view, CancellationToken ct) => view == "teacher" &&
        (await access.Offering(offering, ct)).Offering.LeadId == access.ActorId;

    internal IQueryable<CourseDiscussionMessage> Visible(Guid offering, bool lead)
    {
        var actor = access.ActorId;
        return data.Read<CourseDiscussionMessage>().Where(m => m.OfferingId == offering &&
            (m.PrivateStudentId == null || lead || m.PrivateStudentId == actor));
    }

    internal async Task<bool> CanReadAndMayPost(Guid offeringId, string view, CancellationToken ct)
    {
        var now = data.Now;
        var info = await access.Offering(offeringId, ct);
        var closed = AcademicRules.IsClosed(info.Term, now);
        if (view == "teacher")
        {
            await access.AsTeaching(info, LmsPermissions.Teach, ct);
            return info.Offering.Active && !closed;
        }
        if (view != "student") throw LmsError.Missing();
        await access.AsStudent(LmsPermissions.Chat, ct);
        var own = await access.OwnEnrollment(offeringId, ct);
        var activeStudy = await access.ActiveStudy(ct);
        if (!LmsAccess.CanReadActivities(info, own, activeStudy, now)) throw LmsError.Missing();
        return !closed && LmsAccess.IsCurrentEnrollment(own, activeStudy) && access.HasStudent(LmsPermissions.Send);
    }
}

internal sealed class CourseDiscussionQueries(LmsData data, LmsAccess access, CourseDiscussionAccess room) : ICourseDiscussionQueries
{
    public async Task<CourseDiscussionPage> ListAsync(Guid offeringId, string view, int page, CancellationToken ct)
    {
        if (page is < 1 or > 10000) throw LmsError.Invalid("شمارهٔ صفحه معتبر نیست.");
        var canPost = await room.CanReadAndMayPost(offeringId, view, ct);
        var actor = access.ActorId;
        const int size = 35;
        var lead = await room.IsLead(offeringId, view, ct);
        var rows = await (from m in room.Visible(offeringId, lead)
                          join u in data.Read<ApplicationUser>() on m.SenderId equals u.Id
                          where m.OfferingId == offeringId
                          orderby m.SentUtc descending, m.Id descending
                          select new { m, u.DisplayName })
            .Skip((page - 1) * size).Take(size + 1).ToArrayAsync(ct);
        return new(rows.Take(size).Reverse().Select(x => new CourseDiscussionRow(x.m.Id, x.DisplayName, x.m.SenderId == actor,
            x.m.ByInstructor, x.m.Text, x.m.SentUtc, x.m.VoiceId,
            x.m.ClipJson is { } json ? JsonSerializer.Deserialize<SharedVideoRange>(json) : null,
            x.m.ReplyToId, x.m.PrivateStudentId != null)).ToArray(), canPost, rows.Length > size);
    }
}

internal sealed class CourseDiscussionCommands(LmsData data, LmsAccess access, CourseDiscussionAccess room, ILearningQueries learning, LmsFiles files) : ICourseDiscussionCommands
{
    public async Task<Guid> PostAsync(Guid offeringId, string view, CourseDiscussionPost input, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        if (!await room.CanReadAndMayPost(offeringId, view, ct)) throw LmsError.Denied();
        var now = data.Now;
        var actor = access.ActorId;
        var since = now.AddMinutes(-1);
        if (await data.Read<CourseDiscussionMessage>().CountAsync(x => x.SenderId == actor && x.SentUtc >= since, ct) >= 20)
            throw new UseCaseException(429, "سرعت ارسال پیام بیش از حد مجاز است.");
        Guid? recipient = null;
        string? clip = null;
        if (input.ReplyToId is { } parentId)
        {
            var lead = await room.IsLead(offeringId, view, ct);
            var parent = await room.Visible(offeringId, lead).SingleOrDefaultAsync(m => m.Id == parentId, ct) ?? throw LmsError.Missing();
            recipient = parent.PrivateStudentId; // Replies must inherit the original audience.
        }
        if (input.ReminderId is { } reminderId)
        {
            if (view != "student" || input.ReplyToId.HasValue) throw LmsError.Invalid("ارسال بازه باید به صورت پیام تازهٔ دانشجو باشد.");
            var reminder = await data.Read<VideoReminder>().SingleOrDefaultAsync(m => m.Id == reminderId && m.OwnerId == actor && m.OfferingId == offeringId, ct)
                ?? throw LmsError.Missing();
            var range = VideoReminders.Range(reminder);
            var current = await VideoReminders.DemandVideo(learning, offeringId, range, ct);
            recipient = actor;
            clip = JsonSerializer.Serialize(new SharedVideoRange(range, current.Material.Title));
        }
        if (input.VoiceId is { } voice)
        {
            var cutoff = now.AddDays(-1);
            if (!await data.Read<Media>().AnyAsync(m => m.Id == voice && m.Purpose == MediaPurpose.DiscussionVoice &&
                m.TargetId == offeringId && m.OwnerId == actor && m.CreatedUtc >= cutoff, ct) || !files.Exists(voice) ||
                await data.Read<CourseDiscussionMessage>().AnyAsync(m => m.VoiceId == voice, ct))
                throw LmsError.Invalid("ویس موقت، قابل استفاده یا متعلق به این پیام نیست.");
        }
        var entry = new CourseDiscussionMessage { OfferingId = offeringId, SenderId = actor, ByInstructor = view == "teacher",
            Text = LmsError.Text(input.Text, 2000, optional: input.VoiceId.HasValue || clip != null), SentUtc = now,
            PrivateStudentId = recipient, VoiceId = input.VoiceId, ClipJson = clip, ReplyToId = input.ReplyToId };
        data.Db.Add(entry);
        return await data.Finish(tx, entry.Id, offeringId, ct);
    }
}
