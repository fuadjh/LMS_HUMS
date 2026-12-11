namespace ReusableAccess.Contracts;

public sealed record AiAdminSettings(bool Enabled, string BaseUrl, string Model, string SystemPrompt,
    int MaxOutputTokens, string TokenLimitField, int TimeoutSeconds, bool HasApiKey, Guid? Revision, DateTimeOffset? UpdatedUtc, bool TeacherSuggestionsEnabled = false);

// Not a record: never generate a ToString containing the credential.
public sealed class AiAdminSettingsEdit
{
    public bool Enabled { get; set; }
    public bool TeacherSuggestionsEnabled { get; set; }
    public string? Model { get; set; }
    public string? SystemPrompt { get; set; }
    public int MaxOutputTokens { get; set; } = 512;
    public string? TokenLimitField { get; set; } = "max_completion_tokens";
    public int TimeoutSeconds { get; set; } = 45;
    public string? ApiKey { get; set; }
    public bool RemoveApiKey { get; set; }
    public Guid? ExpectedRevision { get; set; }
    public override string ToString() => nameof(AiAdminSettingsEdit);
}

public sealed record AiChatMessage(string Role, string Content);
public sealed record AiAdminChatInput(AiChatMessage[]? Messages, bool AcceptExternalTransfer = false);
public sealed record AiAdminChatReply(string Text, string Model, string? FinishReason, int? PromptTokens,
    int? CompletionTokens, int? TotalTokens, long ElapsedMilliseconds, string? RequestId);
