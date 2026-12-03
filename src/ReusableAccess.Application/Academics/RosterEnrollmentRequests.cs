using MediatR;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;

namespace ReusableAccess.Application.Academics;

public interface IOfferingRosterEnrollment
{
    Task<RosterEnrollmentResult> Preview(Guid offeringId, string view, RosterEnrollmentInput input, CancellationToken ct);
    Task<RosterEnrollmentResult> Apply(Guid offeringId, string view, RosterEnrollmentInput input, CancellationToken ct);
}

public sealed record PreviewOfferingRosterEnrollmentQuery(Guid OfferingId, string View, RosterEnrollmentInput Input)
    : IRequest<RosterEnrollmentResult>;
public sealed record ApplyOfferingRosterEnrollmentCommand(Guid OfferingId, string View, RosterEnrollmentInput Input)
    : IRequest<RosterEnrollmentResult>, IConcurrencyConflictRequest;

public sealed class OfferingRosterEnrollmentHandlers(IOfferingRosterEnrollment roster) :
    IRequestHandler<PreviewOfferingRosterEnrollmentQuery, RosterEnrollmentResult>,
    IRequestHandler<ApplyOfferingRosterEnrollmentCommand, RosterEnrollmentResult>
{
    public Task<RosterEnrollmentResult> Handle(PreviewOfferingRosterEnrollmentQuery q, CancellationToken ct)
        => roster.Preview(q.OfferingId, q.View, q.Input, ct);

    public Task<RosterEnrollmentResult> Handle(ApplyOfferingRosterEnrollmentCommand c, CancellationToken ct)
        => roster.Apply(c.OfferingId, c.View, c.Input, ct);
}
