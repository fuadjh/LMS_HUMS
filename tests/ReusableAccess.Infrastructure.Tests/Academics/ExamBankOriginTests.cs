using System.Text.Json;
using ReusableAccess.Contracts;
using ReusableAccess.Infrastructure.Academics;
using Xunit;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed class ExamBankOriginTests
{
    private static ExamDesignQuestion Question() => new() { Stem = "متن سؤال", Options = ["الف", "ب", "ج", "د"], Key = 2 };

    [Fact]
    public void ApprovalAndMetadataChangesDoNotLabelAiAsEdited()
    {
        var q = Question();
        var prior = LmsExamDesign.QuestionContent(q);
        q.AiReviewed = true;
        q.Title = "عنوان تازه";
        q.Topic = "مبحث تازه";
        q.Stem = " متن   سؤال ";
        Assert.Equal(ExamBankOrigin.Ai, LmsExamDesign.AfterContentEdit(ExamBankOrigin.Ai, prior, q));
    }

    [Theory]
    [InlineData("stem")]
    [InlineData("option")]
    [InlineData("key")]
    [InlineData("order")]
    public void MaterialChangesMarkAiAsEdited(string change)
    {
        var q = Question();
        var prior = LmsExamDesign.QuestionContent(q);
        switch (change)
        {
            case "stem": q.Stem += " جدید"; break;
            case "option": q.Options[0] = "گزینهٔ تازه"; break;
            case "key": q.Key = 3; break;
            case "order": (q.Options[0],q.Options[1]) = (q.Options[1],q.Options[0]); break;
        }
        Assert.Equal(ExamBankOrigin.AiEdited, LmsExamDesign.AfterContentEdit(ExamBankOrigin.Ai, prior, q));
        Assert.Equal(ExamBankOrigin.Human, LmsExamDesign.AfterContentEdit(ExamBankOrigin.Human, prior, q));
        Assert.Equal(ExamBankOrigin.Unknown, LmsExamDesign.AfterContentEdit(ExamBankOrigin.Unknown, prior, q));
        Assert.Equal(ExamBankOrigin.AiEdited, LmsExamDesign.AfterContentEdit(ExamBankOrigin.AiEdited, prior, Question()));
    }

    [Fact]
    public void OldPayloadWithoutAnOriginRemainsUnknownEvenWithLegacyAiFlags()
    {
        var legacy = JsonSerializer.Deserialize<ExamDesignQuestion>("""{"ai":true,"aiReviewed":true}""", ExamDesignRules.Json);
        Assert.NotNull(legacy);
        Assert.True(legacy.Ai);
        Assert.Equal(ExamBankOrigin.Unknown, legacy.BankOrigin);
        Assert.Null(legacy.AiOriginProof);
    }
}
