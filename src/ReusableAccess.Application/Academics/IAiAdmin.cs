using ReusableAccess.Contracts;

namespace ReusableAccess.Application.Academics;

public interface IAiAdmin
{
    Task<AiAdminSettings> Settings(CancellationToken ct);
    Task<AiAdminSettings> Save(AiAdminSettingsEdit input, CancellationToken ct);
    Task<AiAdminChatReply> Chat(AiAdminChatInput input, CancellationToken ct);
}
