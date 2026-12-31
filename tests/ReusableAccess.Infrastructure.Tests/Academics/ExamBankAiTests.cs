using System.Text.Json;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Infrastructure.Academics;
using Xunit;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed class ExamBankAiTests
{
    private const string Evidence = "نمونه‌گیری طبقه‌ای جمعیت را به گروه‌های مشخص تقسیم می‌کند";
    private const string Stem = "هدف تقسیم جمعیت به طبقه‌ها در این روش چیست؟";
    private static string Wire(string stem = Stem, string evidence = Evidence, int key = 1, int count = 4) =>
        JsonSerializer.Serialize(new { items = new[] { new { stem, options = Enumerable.Range(1,count).Select(i=>$"گزینهٔ {i}").ToArray(),
            key,level=2,rationale="بازبینی منبع",evidence } } });

    [Fact]
    public void ValidSuggestionIsNotAutomaticallyApproved()
    {
        var q=Assert.Single(ExamDesignAi.ParseQuestions(Wire(),Evidence,1,null));
        Assert.True(q.Ai);
        Assert.False(q.AiReviewed);
        Assert.Equal(4,q.Options.Length);
    }

    [Theory]
    [InlineData(0,4)]
    [InlineData(5,4)]
    [InlineData(1,3)]
    [InlineData(1,5)]
    public void RejectsInvalidKeyOrOptionCount(int key,int count) =>
        Assert.Empty(ExamDesignAi.ParseQuestions(Wire(key:key,count:count),Evidence,1,null));

    [Fact]
    public void EvidenceMustBeInSourceAndStemMustNotCopyStyleExample()
    {
        Assert.Empty(ExamDesignAi.ParseQuestions(Wire(evidence:"این عبارت در منبع نیامده است"),Evidence,1,null));
        Assert.Empty(ExamDesignAi.ParseQuestions(Wire(evidence:new string(' ',20)),Evidence,1,null));
        ExamBankAiStyleSample[] style=[new() { Stem=Stem }];
        Assert.Empty(ExamDesignAi.ParseQuestions(Wire(),Evidence,1,null,style));
    }

    [Fact]
    public void RejectsWrongJsonAndMoreThanRequested()
    {
        Assert.Throws<UseCaseException>(()=>ExamDesignAi.ParseQuestions("[]",Evidence,1,null));
        using var doc=JsonDocument.Parse(Wire());
        var item=doc.RootElement.GetProperty("items")[0];
        var over=JsonSerializer.Serialize(new { items=new[] {item,item} });
        Assert.Throws<UseCaseException>(()=>ExamDesignAi.ParseQuestions(over,Evidence,1,null));
    }
}
