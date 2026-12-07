using ReusableAccess.Contracts;

namespace ReusableAccess.Application.Academics;

public interface IOnlineClasses
{
    Task<OnlineSettings> Settings(CancellationToken ct);
    Task<OnlineSettings> SaveSettings(OnlineSettingsEdit edit, CancellationToken ct);
    Task<OnlineSettings> Test(CancellationToken ct);
    Task<OnlineClassFilters> Filters(CancellationToken ct);
    Task<LmsTableSlice<OnlineClassRow>> Dashboard(bool past, Guid? faculty, Guid? major, int page, CancellationToken ct);
    Task<OnlineClassPanel> Panel(Guid offering, string view, CancellationToken ct);
    Task<Guid> Request(Guid offering, CancellationToken ct);
    Task<Guid> End(Guid id, CancellationToken ct);
    Task<OnlineClassLink> Join(Guid id, string view, CancellationToken ct);
    Task<OnlineClassLink> Watch(Guid id, string view, CancellationToken ct);
}
