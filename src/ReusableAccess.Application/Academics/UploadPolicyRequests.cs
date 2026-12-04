using MediatR;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;

namespace ReusableAccess.Application.Academics;

public interface ILmsUploadPolicies
{
    Task<LmsUploadPolicy> GetAsync(CancellationToken ct);
    Task<LmsUploadPolicy> SaveAsync(LmsUploadPolicyEdit input, CancellationToken ct);
}

public sealed record GetLmsUploadPolicyQuery() : IRequest<LmsUploadPolicy>;
public sealed record SaveLmsUploadPolicyCommand(LmsUploadPolicyEdit Input) : IRequest<LmsUploadPolicy>, IConcurrencyConflictRequest;
public sealed record DiscardStagedAssignmentUploadCommand(Guid MediaId) : IRequest<bool>, IConcurrencyConflictRequest;

public sealed class GetLmsUploadPolicyHandler(ILmsUploadPolicies policies) : IRequestHandler<GetLmsUploadPolicyQuery, LmsUploadPolicy>
{
    public Task<LmsUploadPolicy> Handle(GetLmsUploadPolicyQuery request, CancellationToken ct) => policies.GetAsync(ct);
}

public sealed class SaveLmsUploadPolicyHandler(ILmsUploadPolicies policies) : IRequestHandler<SaveLmsUploadPolicyCommand, LmsUploadPolicy>
{
    public Task<LmsUploadPolicy> Handle(SaveLmsUploadPolicyCommand request, CancellationToken ct) => policies.SaveAsync(request.Input, ct);
}

public sealed class DiscardStagedAssignmentUploadHandler(ILmsFileTransport files) : IRequestHandler<DiscardStagedAssignmentUploadCommand, bool>
{
    public Task<bool> Handle(DiscardStagedAssignmentUploadCommand request, CancellationToken ct) => files.DiscardStagedAsync(request.MediaId, ct);
}
