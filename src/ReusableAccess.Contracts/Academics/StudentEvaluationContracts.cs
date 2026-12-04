namespace ReusableAccess.Contracts;

public sealed record EvaluationTask(string Title, decimal? Score, bool Submitted);
public sealed record StudentEvaluationRow(string Name, string Number, decimal? Content, EvaluationTask[] Tasks);
