using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class LmsExamDesign
{
    private const string AiOriginPurpose = "bank-origin-v1";
    private sealed record AiOriginProof(string Content, ExamBankOrigin Origin, DateTimeOffset ExpiresUtc);
    private static readonly Regex OriginWhitespace = new(@"\s+", RegexOptions.CultureInvariant);
    // Ignore editor formatting/spacing, but preserve text, case, option order and key.
    private static string ContentText(string? text) => OriginWhitespace.Replace((text ?? "").Normalize().Trim(), " ");
    internal static string QuestionContent(ExamDesignQuestion q) => Convert.ToHexString(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            Stem = ContentText(ExamDesignRules.Plain(q.Stem)),
            Options = q.Options.Select(ContentText).ToArray(),
            q.Key
        }, ExamDesignRules.Json)));

    internal static ExamBankOrigin AfterContentEdit(ExamBankOrigin source, string previousContent, ExamDesignQuestion question) =>
        source == ExamBankOrigin.Ai && previousContent != QuestionContent(question) ? ExamBankOrigin.AiEdited : source;

    private ExamDesignQuestion BankPlacement(ExamDesignQuestion q, Guid offering)
    {
        var copy = Clone(q,newId:true);
        if (q.BankOrigin is ExamBankOrigin.Ai or ExamBankOrigin.AiEdited) StampAiOrigin(copy,offering,q.BankOrigin);
        return copy;
    }

    private void StampAiOrigin(ExamDesignQuestion q, Guid offering, ExamBankOrigin origin)
    {
        var proof = new AiOriginProof(QuestionContent(q), origin, data.Now.AddDays(1));
        q.AiOriginProof = Convert.ToBase64String(crypto.Pack(AiOriginPurpose,q.Id,offering,access.ActorId,proof));
    }

    private void ResolveDraftOrigins(ExamDesignForm form, ExamDesignForm? prior, Guid offering)
    {
        var old = prior?.Items.ToDictionary(q=>q.Id);
        foreach (var q in form.Items)
        {
            var proofText = q.AiOriginProof;
            q.AiOriginProof = null; // Do not persist or forward the authoring proof.
            q.BankOrigin = ExamBankOrigin.Unknown;
            if (old is not null && old.TryGetValue(q.Id,out var previous) && previous.BankOrigin is (ExamBankOrigin.Ai or ExamBankOrigin.AiEdited))
            {
                q.BankOrigin = AfterContentEdit(previous.BankOrigin,QuestionContent(previous),q);
            }
            else if (proofText is not null)
            {
                if (proofText.Length > 1024) throw LmsError.Invalid("گواه منشأ سؤال معتبر نیست.");
                AiOriginProof proof;
                try
                {
                    proof = crypto.Open<AiOriginProof>(AiOriginPurpose,q.Id,offering,access.ActorId,Convert.FromBase64String(proofText));
                }
                catch (Exception ex) when(ex is FormatException or UseCaseException)
                { throw LmsError.Invalid("گواه منشأ سؤال معتبر نیست؛ پیشنهاد را دوباره دریافت کنید."); }
                if (proof.Origin is not (ExamBankOrigin.Ai or ExamBankOrigin.AiEdited))
                    throw LmsError.Invalid("منشأ این پیشنهاد معتبر نیست.");
                if (proof.ExpiresUtc <= data.Now)
                    throw LmsError.Invalid("مهلت ثبت این پیشنهاد گذشته است؛ پیشنهاد را دوباره دریافت کنید.");
                q.BankOrigin = AfterContentEdit(proof.Origin,proof.Content,q);
            }
            if (q.BankOrigin is ExamBankOrigin.Ai or ExamBankOrigin.AiEdited)
            {
                if (!q.AiReviewed || form.Mode == ExamDesignMode.Written)
                    throw LmsError.Invalid("استاد باید سؤال هوش مصنوعی و کلید آن را پیش از ثبت تأیید کند.");
                q.Ai = true;
            }
        }
    }
}
