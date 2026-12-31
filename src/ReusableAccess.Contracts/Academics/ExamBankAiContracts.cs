namespace ReusableAccess.Contracts;

public static class ExamBankAiLimits
{
    public const int MaxFileBytes = 2_097_152;
    public const int MaxExcerptChars = 16_000;
    public const int MinExcerptChars = 70;
    public const int MaxQuestions = 10;
    public const int MaxSamples = 3;
}

public sealed record ExamBankAiCapabilities(bool PdfText);
public sealed record ExamBankAiSampleRef(Guid Id, Guid Revision);
public sealed record ExamBankAiSampleRequest(ExamBankAiSampleRef[] Samples);
public sealed class ExamBankAiStyleSample
{
    public string Stem { get; init; } = "";
    public string[] Options { get; init; } = [];
}
public sealed class ExamBankAiGenerate
{
    public string Excerpt { get; init; } = "";
    public string Topic { get; init; } = "";
    public int Total { get; init; }
    public ExamBankAiSampleRef[] Samples { get; init; } = [];
    public bool AcceptExternalTransfer { get; init; }
}
public sealed class ExamBankAiDraft
{
    public required ExamDesignQuestion Question { get; init; }
    public required string Receipt { get; init; }
}
public sealed class ExamBankAiSave
{
    public Guid DraftId { get; init; }
    public string Receipt { get; init; } = "";
    public bool Reviewed { get; init; }
    public required ExamBankCreate Question { get; init; }
}
