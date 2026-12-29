using ReusableAccess.Contracts;

namespace ReusableAccess.Application.Academics;

// Server-only inputs. An adapter must select and authorize a single published exam first.
public sealed record ExamItemDefinition(int ChoiceCount, int Key, decimal Weight = 1m, decimal Penalty = 0m);

public static class ExamItemAnalyzer
{
    public const int MaxParticipants = 5_000;
    private const int MinParticipants = 10, MinDiscriminationParticipants = 30, MinCell = 5;

    // Each input row is one eligible candidate; choices and keys are one-based. Null is genuinely blank.
    public static ExamItemAnalysisReport Analyze(IReadOnlyList<ExamItemDefinition> items,
        IReadOnlyList<int?[]> answers, CancellationToken ct = default)
    {
        if (items.Count == 0 || items.Any(i => i.ChoiceCount is < 2 or > 6 || i.Key < 1 || i.Key > i.ChoiceCount ||
                i.Weight <= 0m || i.Penalty < 0m || i.Penalty > i.Weight))
            throw new ArgumentException("Invalid multiple-choice exam definition.", nameof(items));
        int n = answers.Count;
        if (n > MaxParticipants) throw new ArgumentException("Analysis capacity exceeded.", nameof(answers));
        if (n < MinParticipants) return new(null, []);
        var totals = new decimal[n];
        var counts = items.Select(i => new int[i.ChoiceCount + 1]).ToArray();
        for (int a = 0; a < n; a++)
        {
            ct.ThrowIfCancellationRequested();
            if (answers[a].Length != items.Count) throw new ArgumentException("Invalid answer length.", nameof(answers));
            for (int j = 0; j < items.Count; j++)
            {
                var choice = answers[a][j];
                if (choice.HasValue && (choice.Value < 1 || choice.Value > items[j].ChoiceCount))
                    throw new ArgumentException("Invalid answer option.", nameof(answers));
                counts[j][choice ?? 0]++;
                totals[a] += Score(items[j], choice);
            }
        }

        var rows = new ItemAnalysisRow[items.Count];
        int group = (int)decimal.Round(n * .27m, 0, MidpointRounding.AwayFromZero);
        ItemOptionStatistic Option(int count) => new(count, (int)(100L * count / n));
        for (int j = 0; j < rows.Length; j++)
        {
            ct.ThrowIfCancellationRequested();
            var item = items[j];
            var frequencies = counts[j];
            var correct = frequencies[item.Key];
            bool visible = correct >= MinCell && n - correct >= MinCell;
            bool visibleOptions = visible && frequencies.All(c => c == 0 || c >= MinCell);
            decimal? p = visible ? Round(correct / (decimal)n) : null;
            decimal? d = null;
            var band = ItemReviewBand.Unavailable;
            var availability = ItemMetricAvailability.Suppressed;
            if (visible)
            {
                availability = n < MinDiscriminationParticipants ? ItemMetricAvailability.InsufficientSample : ItemMetricAvailability.NoRanking;
                if (n >= MinDiscriminationParticipants && items.Count > 1)
                {
                    var ranked = new (decimal RestScore, bool Correct)[n];
                    for (int a = 0; a < n; a++)
                    {
                        var choice = answers[a][j];
                        ranked[a] = (totals[a] - Score(item, choice), choice == item.Key);
                    }
                    Array.Sort(ranked, static (x, y) => x.RestScore.CompareTo(y.RestScore));
                    // Do not arbitrarily split equal scores at either cutoff.
                    if (ranked[group - 1].RestScore != ranked[group].RestScore && ranked[n - group - 1].RestScore != ranked[n - group].RestScore)
                    {
                        int net = 0;
                        for (int a = 0; a < group; a++)
                            net += (ranked[n - 1 - a].Correct ? 1 : 0) - (ranked[a].Correct ? 1 : 0);
                        decimal raw = net / (decimal)group;
                        d = Round(raw);
                        band = Classify(raw);
                        availability = ItemMetricAvailability.Available;
                    }
                }
            }
            rows[j] = new(j + 1, item.ChoiceCount, p, d, availability, band,
                visibleOptions ? Option(frequencies[0]) : null,
                visibleOptions ? frequencies.Skip(1).Select(Option).ToArray() : null);
        }
        return new(n, rows);
    }

    private static decimal Round(decimal number) => decimal.Round(number, 3, MidpointRounding.AwayFromZero);
    private static decimal Score(ExamItemDefinition item, int? answer) => answer is null ? 0 : answer == item.Key ? item.Weight : -item.Penalty;
    private static ItemReviewBand Classify(decimal d) => d switch
    {
        < 0m => ItemReviewBand.Negative, < .20m => ItemReviewBand.Weak,
        < .30m => ItemReviewBand.Review, < .40m => ItemReviewBand.Good, _ => ItemReviewBand.Strong
    };
}
