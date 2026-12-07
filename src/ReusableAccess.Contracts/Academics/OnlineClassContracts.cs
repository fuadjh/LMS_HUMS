namespace ReusableAccess.Contracts;

public sealed record OnlineSettings(string Url, bool HasSecret, int Capacity, int RetentionDays, bool ProtectedPlayback, int? ConnectedUsers = null);
public sealed record OnlineSettingsEdit(string Url, string? Secret, int Capacity, int RetentionDays);
public sealed record OnlineClassRow(Guid Id, string Name, string Teacher, int Reserved, int Present, int ObservedUnique,
    DateTimeOffset Requested, DateTimeOffset? Started, DateTimeOffset? Ended, DateTimeOffset? Observed,
    string State, string Recording, bool CanJoin, bool CanEnd, bool CanWatch);
public sealed record OnlineClassPanel(bool CanRequest, OnlineClassRow[] Sessions);
public sealed record OnlineClassAction(string View);
public sealed record OnlineClassLink(string Url);

public sealed record OnlineClassFilters(CatalogRow[] Faculties, CatalogRow[] Majors);
