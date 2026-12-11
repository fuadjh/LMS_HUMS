using ReusableAccess.Contracts;
namespace ReusableAccess.Application.Academics;

public interface IVideoReminders
{
    Task<VideoReminderRow[]> List(Guid offering, CancellationToken ct);
    Task<VideoReminderRow> Save(Guid offering, VideoReminderInput input, CancellationToken ct);
    Task<bool> Remove(Guid offering, Guid id, CancellationToken ct);
}
