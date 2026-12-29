namespace ReusableAccess.Contracts;

public enum ItemReviewBand { Unavailable, Negative, Weak, Review, Good, Strong }
public enum ItemMetricAvailability { Available, Suppressed, InsufficientSample, NoRanking }

public sealed record ItemOptionStatistic(int Count, int Percent);
public sealed record ItemAnalysisRow(int Number, int ChoiceCount, decimal? Difficulty,
    decimal? Discrimination, ItemMetricAvailability DiscriminationAvailability, ItemReviewBand Band,
    ItemOptionStatistic? Blank, ItemOptionStatistic[]? Options);
public sealed record ExamItemAnalysisReport(int? Participants, ItemAnalysisRow[] Items);
