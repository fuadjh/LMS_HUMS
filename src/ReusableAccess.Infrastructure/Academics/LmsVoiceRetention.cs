using Microsoft.EntityFrameworkCore;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal static class LmsVoiceRetention
{
    internal static bool IsVoice(MediaPurpose purpose) => purpose is MediaPurpose.StudentAssignmentVoice or MediaPurpose.TeacherAssignmentVoice or MediaPurpose.DiscussionVoice;

    private static IQueryable<Media> Due(LmsData data, DateTimeOffset now)
    {
        var oldest = now.AddDays(-1);
        var ended = from a in data.Read<Assessment>() join o in data.Read<Offering>() on a.OfferingId equals o.Id
                    join t in data.Read<Term>() on o.TermId equals t.Id
                    where t.EndsUtc <= now select a.Id;
        return data.Read<Media>().Where(m =>
            m.Purpose == MediaPurpose.StudentAssignmentVoice && (ended.Contains(m.TargetId) ||
                m.CreatedUtc < oldest && !data.Read<SubmissionFile>().Any(x => x.MediaId == m.Id)) ||
            m.Purpose == MediaPurpose.TeacherAssignmentVoice && m.CreatedUtc < oldest && !data.Read<AssessmentGrade>().Any(x => x.VoiceId == m.Id) ||
            m.Purpose == MediaPurpose.DiscussionVoice && m.CreatedUtc < oldest && !data.Read<CourseDiscussionMessage>().Any(x => x.VoiceId == m.Id));
    }

    // Returns false when a file could not be removed; the row remains for a later run.
    internal static async Task<bool> Run(LmsData data, LmsFiles files, DateTimeOffset now, CancellationToken ct)
    {
        var ids = await Due(data, now).OrderBy(m => m.CreatedUtc).ThenBy(m => m.Id).Select(m => m.Id).Take(200).ToArrayAsync(ct);
        var healthy = true;
        foreach (var id in ids)
        {
            await using var tx = await data.Transaction(ct);
            var row = await Due(data, data.Now).SingleOrDefaultAsync(x => x.Id == id, ct);
            if (row is null) continue;
            if (!files.TryDeleteVoice(id)) { healthy = false; continue; }
            if (row.Purpose == MediaPurpose.StudentAssignmentVoice)
                await data.Db.Set<SubmissionFile>().Where(x => x.MediaId == id).ExecuteDeleteAsync(ct);
            await data.Db.Set<Media>().Where(x => x.Id == id).ExecuteDeleteAsync(ct);
            await data.Db.Set<UploadAttempt>().Where(x => x.Id == id).ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.State, UploadState.Discarded).SetProperty(x => x.Code, "voice-expired").SetProperty(x => x.UpdatedUtc, now), ct);
            await tx.CommitAsync(ct);
        }
        return healthy;
    }
}
