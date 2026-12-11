using MediatR;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;

namespace ReusableAccess.Application.Academics;

public interface IOfferingAssignmentReview
{
    Task<LmsTableSlice<AssignmentReviewRow>> ListAsync(Guid offeringId, bool pending, string? search, LmsTablePage page, CancellationToken ct);
    Task<LmsTableSlice<StudentEvaluationRow>> EvaluateAsync(Guid offeringId, LmsTablePage page, string? search, CancellationToken ct);
    Task<AssignmentReviewDetail> DetailAsync(Guid offeringId, Guid submissionId, CancellationToken ct);
    Task<Guid> GradeAsync(Guid offeringId, Guid submissionId, AssignmentReviewGradeInput input, CancellationToken ct);
}

public sealed record GetOfferingAssignmentReviewQuery(Guid OfferingId, bool Pending, string? Search, LmsTablePage Page)
    : IRequest<LmsTableSlice<AssignmentReviewRow>>;

public sealed record GetOfferingAssignmentReviewDetailQuery(Guid OfferingId, Guid SubmissionId) : IRequest<AssignmentReviewDetail>;

public sealed record SaveOfferingAssignmentReviewGradeCommand(Guid OfferingId, Guid SubmissionId, AssignmentReviewGradeInput Input)
    : IRequest<Guid>, IConcurrencyConflictRequest;

public sealed class GetOfferingAssignmentReviewHandler(IOfferingAssignmentReview feature)
    : IRequestHandler<GetOfferingAssignmentReviewQuery, LmsTableSlice<AssignmentReviewRow>>
{
    public Task<LmsTableSlice<AssignmentReviewRow>> Handle(GetOfferingAssignmentReviewQuery request, CancellationToken ct)
        => feature.ListAsync(request.OfferingId, request.Pending, request.Search, request.Page, ct);
}

public sealed class GetOfferingAssignmentReviewDetailHandler(IOfferingAssignmentReview feature)
    : IRequestHandler<GetOfferingAssignmentReviewDetailQuery, AssignmentReviewDetail>
{
    public Task<AssignmentReviewDetail> Handle(GetOfferingAssignmentReviewDetailQuery request, CancellationToken ct)
        => feature.DetailAsync(request.OfferingId, request.SubmissionId, ct);
}

public sealed class SaveOfferingAssignmentReviewGradeHandler(IOfferingAssignmentReview feature)
    : IRequestHandler<SaveOfferingAssignmentReviewGradeCommand, Guid>
{
    public Task<Guid> Handle(SaveOfferingAssignmentReviewGradeCommand request, CancellationToken ct)
        => feature.GradeAsync(request.OfferingId, request.SubmissionId, request.Input, ct);
}
