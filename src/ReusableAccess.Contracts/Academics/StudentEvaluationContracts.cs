namespace ReusableAccess.Contracts;

public sealed record EvaluationTask(string Title, decimal? Score, bool Submitted);
public sealed record EvaluationExam(string Title, decimal Score, decimal Scale);
public sealed record StudentEvaluationRow(string Name, string Number, decimal? Content, EvaluationTask[] Tasks)
{
    public decimal? PublishedExamOutOfTwenty { get; init; }
    public EvaluationExam[] PublishedExams { get; init; } = [];
}

// Shared by the read-only preview and its Excel export. A missing criterion is not zero.
public sealed record EvaluationWeights(decimal? Content, decimal? Assignment, decimal? Quiz)
{
    public bool IsValid => Valid(Content) && Valid(Assignment) && Valid(Quiz);
    private static bool Valid(decimal? weight) => weight is null or (>= 0 and <= 100);

    public decimal? Calculate(decimal? content, decimal? assignment)
    {
        if (!IsValid) return null;
        var cw = content.HasValue ? Content.GetValueOrDefault() : 0;
        var aw = assignment.HasValue ? Assignment.GetValueOrDefault() : 0;
        return cw + aw == 0 ? null : (cw * content.GetValueOrDefault() + aw * assignment.GetValueOrDefault()) / (cw + aw);
    }
}
