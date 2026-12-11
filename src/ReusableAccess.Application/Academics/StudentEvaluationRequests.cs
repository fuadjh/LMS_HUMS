using MediatR;
using ReusableAccess.Contracts;

namespace ReusableAccess.Application.Academics;

public sealed record GetStudentEvaluationQuery(Guid OfferingId, LmsTablePage Page, string? Search = null)
    : IRequest<LmsTableSlice<StudentEvaluationRow>>;

public sealed class GetStudentEvaluationHandler(IOfferingAssignmentReview review)
    : IRequestHandler<GetStudentEvaluationQuery, LmsTableSlice<StudentEvaluationRow>>
{
    public Task<LmsTableSlice<StudentEvaluationRow>> Handle(GetStudentEvaluationQuery request, CancellationToken ct)
        => review.EvaluateAsync(request.OfferingId, request.Page, request.Search, ct);
}
