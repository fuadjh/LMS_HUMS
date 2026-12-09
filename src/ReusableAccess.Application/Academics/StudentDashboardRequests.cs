using MediatR;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;

namespace ReusableAccess.Application.Academics;

public interface IStudentDashboard
{
    Task<StudentDashboardData> Read(int page, CancellationToken ct);
    Task<UniversityBranding> PanelBranding(CancellationToken ct);
    Task<UniversityBranding> AdminBranding(CancellationToken ct);
    Task<UniversityBranding> SaveBranding(UniversityBrandingEdit edit, CancellationToken ct);
    Task<bool> Mark(StudentDashboardReceipt input, CancellationToken ct);
}

public sealed record GetStudentDashboard(int Page) : IRequest<StudentDashboardData>;
public sealed record GetPanelBranding() : IRequest<UniversityBranding>;
public sealed record GetDashboardBranding() : IRequest<UniversityBranding>;
public sealed record SaveDashboardBranding(UniversityBrandingEdit Input) : IRequest<UniversityBranding>, IConcurrencyConflictRequest;
public sealed record MarkStudentDashboardSeen(StudentDashboardReceipt Input) : IRequest<bool>, IConcurrencyConflictRequest;

public sealed class StudentDashboardHandlers(IStudentDashboard feature) : IRequestHandler<GetStudentDashboard, StudentDashboardData>,
    IRequestHandler<GetPanelBranding, UniversityBranding>, IRequestHandler<GetDashboardBranding, UniversityBranding>, IRequestHandler<SaveDashboardBranding, UniversityBranding>,
    IRequestHandler<MarkStudentDashboardSeen, bool>
{
    public Task<StudentDashboardData> Handle(GetStudentDashboard r, CancellationToken ct) => feature.Read(r.Page, ct);
    public Task<UniversityBranding> Handle(GetPanelBranding r, CancellationToken ct) => feature.PanelBranding(ct);
    public Task<UniversityBranding> Handle(GetDashboardBranding r, CancellationToken ct) => feature.AdminBranding(ct);
    public Task<UniversityBranding> Handle(SaveDashboardBranding r, CancellationToken ct) => feature.SaveBranding(r.Input, ct);
    public Task<bool> Handle(MarkStudentDashboardSeen r, CancellationToken ct) => feature.Mark(r.Input, ct);
}
