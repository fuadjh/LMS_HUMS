using ReusableAccess.Contracts;

namespace ReusableAccess.Application.Academics;

public interface ICourseSyllabi
{
    Task<SyllabusManagement> Manage(Guid course, int page, CancellationToken ct);
    Task<SyllabusView> Version(Guid course, Guid version, CancellationToken ct);
    Task<SyllabusPreview> Preview(Guid course, Guid media, CancellationToken ct);
    Task<SyllabusVersionInfo> Stage(Guid course, Guid media, CancellationToken ct);
    Task<SyllabusVersionInfo> Publish(Guid course, Guid version, CancellationToken ct);
    Task<SyllabusPublished> ForOffering(Guid offering, string view, CancellationToken ct);
}
