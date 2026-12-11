namespace ReusableAccess.Domain.Academics;

// A single application-wide connection with independent admin and teacher switches.
public sealed class AiProviderSetting
{
    public int Id { get; set; } = 1;
    public bool Enabled { get; set; }
    public bool TeacherSuggestionsEnabled { get; set; }
    public string ProtectedApiKey { get; set; } = "";
    public string Model { get; set; } = "";
    public string SystemPrompt { get; set; } = "به فارسی، کوتاه و روشن پاسخ بده.";
    public int MaxOutputTokens { get; set; } = 512;
    public string TokenLimitField { get; set; } = "max_completion_tokens";
    public int TimeoutSeconds { get; set; } = 45;
    public Guid Revision { get; set; } = Guid.NewGuid();
    public DateTimeOffset UpdatedUtc { get; set; }
}
