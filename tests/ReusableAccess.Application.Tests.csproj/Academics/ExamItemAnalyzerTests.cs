using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;
using Xunit;
using Assert = Xunit.Assert;

namespace ReusableAccess.Application.Tests.Academics;

public sealed class ExamItemAnalyzerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DetectsPositiveAndNegativeDiscriminationUsingRestScore(bool reverse)
    {
        // With rest-score splits at 8/8 for N=30, no equal-score group straddles a cutoff.
        ExamItemDefinition[] items = [new(6, 6), new(4, 1, 2), new(4, 1)];
        var answers = Enumerable.Range(0, 30).Select(i => new int?[]
        {
            (reverse ? i < 8 : i >= 22) ? 6 : 2,
            i >= 22 ? 1 : 2,
            i >= 8 ? 1 : 2
        }).ToArray();
        var row = ExamItemAnalyzer.Analyze(items, answers).Items[0];
        Assert.Equal(.267m, row.Difficulty!.Value);
        Assert.Equal(reverse ? -1m : 1m, row.Discrimination!.Value);
        Assert.Equal(reverse ? ItemReviewBand.Negative : ItemReviewBand.Strong, row.Band);
        Assert.Equal(new ItemOptionStatistic(8, 26), row.Options![5]);
        Assert.Equal(new ItemOptionStatistic(0, 0), row.Blank);
    }

    [Fact]
    public void SuppressesSmallSamplesAndRareOptionsWithoutInventingZeros()
    {
        ExamItemDefinition[] items = [new(5, 5)];
        var answers = Enumerable.Range(0, 10).Select(i => new int?[] { i < 5 ? 5 : i < 9 ? 1 : null }).ToArray();
        var small = ExamItemAnalyzer.Analyze(items, answers[..9]);
        Assert.Null(small.Participants);
        Assert.Empty(small.Items);
        var row = Assert.Single(ExamItemAnalyzer.Analyze(items, answers).Items);
        Assert.Equal(.5m, row.Difficulty!.Value);
        Assert.Null(row.Blank);
        Assert.Null(row.Options);
        Assert.Null(row.Discrimination);
        Assert.Equal(ItemMetricAvailability.InsufficientSample, row.DiscriminationAvailability);
    }

    [Fact]
    public void TiesAndSingleItemDoNotProduceAnArtificialDiscrimination()
    {
        var rows = Enumerable.Range(0, 30).Select(i => new int?[] { i < 15 ? 1 : 2, 1 }).ToArray();
        var tied = ExamItemAnalyzer.Analyze([new(4, 1), new(4, 1)], rows).Items[0];
        Assert.Null(tied.Discrimination);
        Assert.Equal(ItemMetricAvailability.NoRanking, tied.DiscriminationAvailability);
        Assert.Null(Assert.Single(ExamItemAnalyzer.Analyze([new(4, 1)], rows.Select(a => a[..1]).ToArray()).Items).Discrimination);
    }

    [Fact]
    public void RejectsSevenChoicesAndOutOfRangeResponses()
    {
        var answers = Enumerable.Repeat(new int?[] { 7 }, 10).ToArray();
        Assert.Throws<ArgumentException>(() => ExamItemAnalyzer.Analyze([new(7, 1)], answers));
        Assert.Throws<ArgumentException>(() => ExamItemAnalyzer.Analyze([new(6, 1)], answers));
    }
}
