using Microsoft.EntityFrameworkCore;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class LmsExamDesign
{
    private const string BankAiReceiptPurpose = "bank-ai-draft-v1";
    private sealed record BankAiReceipt(string OriginalContent, string Evidence, DateTimeOffset ExpiresUtc);

    private async Task DemandBankAi(Guid course, CancellationToken ct)
    {
        await DemandBank(course,true,ct);
        if (!await ai.BankEnabled(ct)) throw LmsError.Denied();
    }

    public async Task<ExamBankAiCapabilities> BankAiCapabilities(Guid course, CancellationToken ct)
    {
        await DemandBankAi(course,ct);
        return new(ai.PdfText);
    }

    public async Task<string> ExtractBankAiSource(Guid course, ExamDesignUpload input, CancellationToken ct)
    {
        await DemandBankAi(course,ct);
        var excerpt = await ai.Extract(input,ct);
        if (excerpt.Length > ExamBankAiLimits.MaxExcerptChars)
            throw LmsError.Invalid("متن استخراج‌شده بیش از ۱۶٬۰۰۰ نویسه است؛ فایل کوتاه‌تر یا گزیدهٔ دستی وارد کنید.");
        return excerpt;
    }

    public async Task<ExamBankAiStyleSample[]> PreviewBankAiSamples(Guid course, ExamBankAiSampleRequest input, CancellationToken ct)
    {
        await DemandBankAi(course,ct);
        return await BankAiSamples(course,input.Samples,ct);
    }

    private async Task<ExamBankAiStyleSample[]> BankAiSamples(Guid course, ExamBankAiSampleRef[]? refs, CancellationToken ct)
    {
        if (refs is not { Length: >=1 and <=ExamBankAiLimits.MaxSamples } || refs.Any(r=>r is null || r.Id==Guid.Empty) ||
            refs.Select(r=>r.Id).Distinct().Count()!=refs.Length)
            throw LmsError.Invalid("۱ تا ۳ نمونهٔ متفاوت از بانک همین درس انتخاب کنید.");
        var ids = refs.Select(r=>r.Id).ToArray();
        var rows = await OwnBank(course).Where(r=>ids.Contains(r.Id))
            .Select(r=>new { r.Id,r.ManagementRevision,r.Body }).ToDictionaryAsync(r=>r.Id,ct);
        if (rows.Count != refs.Length) throw LmsError.Missing();
        return refs.Select(r=>
        {
            ct.ThrowIfCancellationRequested();
            var row=rows[r.Id];
            if ((row.ManagementRevision ?? row.Id)!=r.Revision)
                throw LmsError.Conflict("نمونه‌ای تغییر کرده است؛ انتخاب نمونه‌ها را بازخوانی کنید.");
            var q=crypto.Open<ExamDesignQuestion>("bank",row.Id,course,access.ActorId,row.Body);
            // Keep only bounded, visible plain text. No answer key / identity / assessment records.
            return new ExamBankAiStyleSample
            {
                Stem=StyleText(ExamDesignRules.Plain(q.Stem),900),
                Options=q.Options.OfType<string>().Where(x=>!string.IsNullOrWhiteSpace(x)).Take(6).Select(x=>StyleText(x,220)).ToArray()
            };
        }).ToArray();
    }

    private static string StyleText(string value, int limit)
    {
        var text=value.Trim();
        if (text.Length<=limit) return text;
        var end=char.IsHighSurrogate(text[limit-1]) ? limit-1 : limit;
        return text[..end]+"…";
    }

    public async Task<ExamBankAiDraft[]> GenerateBankAi(Guid course, ExamBankAiGenerate input, CancellationToken ct)
    {
        await DemandBankAi(course,ct);
        if (!input.AcceptExternalTransfer) throw LmsError.Invalid("ارسال گزیده و نمونه‌های نمایش‌داده‌شده باید تأیید شود.");
        if (input.Total is <1 or >ExamBankAiLimits.MaxQuestions) throw LmsError.Invalid("تعداد سؤال باید بین ۱ و ۱۰ باشد.");
        var topic=LmsError.Text(input.Topic,100);
        var excerpt=LmsError.Text(input.Excerpt,ExamBankAiLimits.MaxExcerptChars);
        if (excerpt.Length<ExamBankAiLimits.MinExcerptChars) throw LmsError.Invalid("گزیدهٔ منبع باید دست‌کم ۷۰ نویسه داشته باشد.");
        var samples=await BankAiSamples(course,input.Samples,ct);
        var generated=await ai.GenerateForBank(excerpt, topic, input.Total, samples, ct);
        var expires=data.Now.AddDays(1);
        return generated.Select(q=>
        {
            q.Topic=topic;
            var receipt=new BankAiReceipt(QuestionContent(q),q.TeacherEvidence!,expires);
            return new ExamBankAiDraft
            {
                Question=q,
                Receipt=Convert.ToBase64String(crypto.Pack(BankAiReceiptPurpose,q.Id,course,access.ActorId,receipt))
            };
        }).ToArray();
    }

    public Task<Guid> SaveBankAi(Guid course, ExamBankAiSave input, CancellationToken ct) => Write(async ()=>
    {
        await using var tx=await data.Transaction(ct);
        await DemandBankAi(course,ct);
        if (!input.Reviewed || input.DraftId==Guid.Empty || input.Receipt is not { Length: >0 and <=8192 } || input.Question is null)
            throw LmsError.Invalid("سؤال، گزینه‌ها و کلید را بازبینی و تأیید کنید.");
        BankAiReceipt receipt;
        try
        {
            receipt=crypto.Open<BankAiReceipt>(BankAiReceiptPurpose,input.DraftId,course,access.ActorId,Convert.FromBase64String(input.Receipt));
        }
        catch (Exception ex) when (ex is FormatException or UseCaseException)
        { throw LmsError.Invalid("گواه پیشنهاد معتبر نیست؛ پیشنهاد را دوباره دریافت کنید."); }
        if (receipt.ExpiresUtc<=data.Now) throw LmsError.Invalid("مهلت بازبینی این پیشنهاد تمام شده است؛ آن را دوباره دریافت کنید.");
        // The verified draft identifier doubles as the row identifier. A retry cannot insert another row.
        var u=input.Question;
        var q=new ExamDesignQuestion
        {
            Id=input.DraftId,Title=u.Title,Stem=u.Stem,Topic=LmsError.Text(u.Topic,100),Level=u.Level,
            Options=u.Options,Key=u.Key,Ai=true,AiReviewed=true,TeacherEvidence=receipt.Evidence
        };
        ApplyBankDetails(q,u.Details);
        ExamDesignRules.ValidateQuestion(q);
        if (q.Options is not {Length:4} || q.Options.Any(string.IsNullOrWhiteSpace))
            throw LmsError.Invalid("سؤال پیشنهادی باید دقیقاً چهار گزینهٔ پُر و متفاوت داشته باشد.");
        q.BankOrigin=AfterContentEdit(ExamBankOrigin.Ai,receipt.OriginalContent,q);
        var existing=await BankRows(course).SingleOrDefaultAsync(r=>r.Id==input.DraftId,ct);
        if (existing is not null)
        {
            if (existing.RetiredUtc is not null || !SameAuthoredQuestion(BankBody(existing,true),q))
                throw LmsError.Conflict("این پیشنهاد قبلاً ثبت شده است؛ برای تغییر آن از ویرایش بانک استفاده کنید.");
            data.Resource(existing.Id);
            return existing.Id;
        }
        await EnsureBankEntrySpace(course,q,ct);
        var entry=NewBankItem(q,course,null,input.DraftId);
        data.Db.Add(entry);
        return await data.Finish(tx,entry.Id,entry.Id,ct);
    });
}
