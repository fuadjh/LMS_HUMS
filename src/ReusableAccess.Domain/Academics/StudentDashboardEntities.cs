namespace ReusableAccess.Domain.Academics;

public sealed class UniversityDashboardSettings
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public byte[]? LogoPng { get; set; }
}

public sealed class StudentDashboardSeen
{
    public Guid UserId { get; set; }
    public string Kind { get; set; } = "";
    public Guid ItemId { get; set; }
}
