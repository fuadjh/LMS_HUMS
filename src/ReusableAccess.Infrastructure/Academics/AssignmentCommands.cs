using Microsoft.EntityFrameworkCore;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class AssignmentCommands(LmsData data, LmsAccess access, LmsOfferings offerings,
    LmsUploadPolicies policies, LmsPrivateStorage storage) : IAssignmentCommands
{
    public async Task<Guid> SaveAsync(Guid offeringId, AssessmentEdit input, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        var info = await offerings.Editable(offeringId, LmsPermissions.Content, ct);
        var a = input.Id is { } id ? await Tracked(offeringId, id, ct) : new Assessment { OfferingId = offeringId };
        if (input.Id is not null)
        {
            CheckRevision(a, input.ExpectedRevision);
            if (a.PublishedUtc is not null || await data.Read<Submission>().AnyAsync(x => x.AssessmentId == a.Id, ct))
                throw LmsError.Conflict("ارزیابی دارای انتشار یا پاسخ است؛ مهلت تکلیف از مسیر تمدید تغییر می‌کند.");
        }
        var due = LmsError.Instant(input.DueUtc);
        var opens = input.OpensUtc is { } time ? LmsError.Instant(time) : (DateTimeOffset?)null;
        if (due <= data.Now || due < info.Term.StartsUtc || due > info.Term.EndsUtc || opens >= due || opens < info.Term.StartsUtc)
            throw LmsError.Invalid("موعد باید در آینده و در نیم‌سال باشد؛ آغاز ارسال باید پیش از موعد باشد.");
        if (input.TemplateVersionId is { } versionId)
        {
            if (input.Id is not null || input.Quiz is not null) throw LmsError.Invalid("نسخهٔ الگو فقط برای ایجاد تکلیف تازه است.");
            var template = await OwnVersion(versionId, ct);
            a.TemplateVersionId = template.Id;
            a.Title = TemplateSemesterTitle.BaseTitle(template.Title);
            a.Prompt = template.Prompt;
            a.Rubric = template.Rubric;
            a.MaxScore = template.MaxScore;
            a.MaxAttempts = template.MaxAttempts;
            a.QuizSpec = null;
        }
        else
        {
            ScoreAndAttempts(input.MaxScore, input.MaxAttempts);
            a.Title = LmsError.Text(input.Title, 180);
            var prompt = input.Quiz is null ? RichBody.Text(input.Prompt, 16000) : LmsError.Text(input.Prompt, 16000);
            if (input.Quiz is not null && RichDocument.IsRich(prompt)) throw LmsError.Invalid("صورت آزمون باید متن ساده باشد.");
            if (RichBody.IntroducesImages(prompt, a.Prompt)) await access.AsTeaching(info, LmsPermissions.LessonUpload, ct);
            a.Prompt = prompt;
            a.Rubric = LmsError.Text(input.Rubric, 8000, true);
            a.MaxScore = input.MaxScore;
            a.MaxAttempts = input.MaxAttempts;
            a.QuizSpec = AssessmentQuiz.Validate(input.Quiz);
        }
        a.OpensUtc = opens;
        a.DueUtc = due;
        a.CutoffUtc = due;
        a.VisibleUntilUtc = null; // An explicit edit of a never-published draft sets its own dates.
        a.ExtensionPenalty = null;
        a.Active = input.Active;
        a.Revision = Guid.NewGuid();
        if (input.Id is null)
        {
            if (input.PromptFileIds is { Length: > 0 })
                throw LmsError.Invalid("ابتدا پیش‌نویس را ذخیره کنید و سپس فایل صورت تکلیف را به همان تکلیف پیوست کنید.");
            data.Db.Add(a);
        }
        else if (input.PromptFileIds is not null || a.QuizSpec is not null)
        {
            await SavePromptFiles(info, a, input.PromptFileIds, ct);
        }
        return await data.Finish(tx, a.Id, a.Id, ct);
    }

    private async Task SavePromptFiles(OfferingInfo info, Assessment assessment, Guid[]? requested, CancellationToken ct)
    {
        if (requested is { Length: > UploadLimits.AttachmentMaxFiles } || requested is not null &&
            (requested.Any(id => id == Guid.Empty) || requested.Distinct().Count() != requested.Length))
            throw LmsError.Invalid("تعداد یا شناسهٔ پیوست‌ها معتبر نیست.");
        var id = assessment.Id;
        var linked = await data.Db.Set<AssignmentPromptFile>().Where(x => x.AssessmentId == id).ToArrayAsync(ct);
        if (assessment.QuizSpec is not null && (requested?.Length ?? linked.Length) != 0)
            throw LmsError.Invalid("آزمون چهارگزینه‌ای پیوست ندارد؛ ابتدا پیوست‌های پیش‌نویس را جدا کنید.");
        if (requested is null) return;

        var existing = linked.Select(x => x.MediaId).ToHashSet();
        var additions = requested.Where(x => !existing.Contains(x)).ToArray();
        if (additions.Length != 0)
        {
            if (!assessment.Active) throw LmsError.Conflict("فقط پیش‌نویس فعال تکلیف پیوست جدید می‌پذیرد.");
            await access.AsTeaching(info, LmsPermissions.Teach, ct);
            await access.AsTeaching(info, LmsPermissions.LessonUpload, ct);
            var assets = await data.Read<Media>().Where(m => requested.Contains(m.Id) && m.TargetId == id &&
                m.Purpose == MediaPurpose.AssignmentPrompt).ToArrayAsync(ct);
            var byId = assets.ToDictionary(m => m.Id);
            if (assets.Length != requested.Length || additions.Any(x => byId[x].OwnerId != access.ActorId || !storage.Exists(x)))
                throw LmsError.Missing();
            var quota = (await policies.Current(ct)).Prompt;
            if (!quota.Fits(assets.Length, assets.Sum(m => m.Bytes)) ||
                additions.Any(x => !quota.AllowsFile(byId[x].Bytes) || !LmsFiles.Allowed(MediaPurpose.AssignmentPrompt, byId[x].Extension)))
                throw LmsError.Invalid("تعداد، نوع، حجم فایل یا مجموع حجم پیوست‌های صورت تکلیف از سقف فعلی مجاز خارج است.");
        }
        // A lower quota does not invalidate links already saved or prevent removing them from a draft.
        var keep = requested.ToHashSet();
        data.Db.RemoveRange(linked.Where(x => !keep.Contains(x.MediaId)));
        data.Db.AddRange(additions.Select(x => new AssignmentPromptFile { AssessmentId = id, MediaId = x }));
    }

    public async Task<bool> PublishAsync(Guid offeringId, Guid assessmentId, PublishAssessmentInput input, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        var info = await offerings.Editable(offeringId, LmsPermissions.Publish, ct);
        var a = await Tracked(offeringId, assessmentId, ct);
        if (a.PublishedUtc is not null) return true;
        CheckRevision(a, input.Revision);
        var now = data.Now;
        if (!a.Active || !AssignmentPolicies.Configured(a, info.Term) || AssignmentPolicies.Deadline(a) <= now)
            throw LmsError.Conflict("برای انتشار، ارزیابی باید فعال و مهلت آن معتبر و در آینده باشد.");
        a.PublishedUtc = now;
        a.Revision = Guid.NewGuid();
        return await data.Finish(tx, true, a.Id, ct);
    }

    public async Task<Guid> ExtendAsync(Guid offeringId, Guid assessmentId, ExtendAssignmentInput input, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        // Content permission is allowed only for the lead by AsTeaching, even when a co-teacher may grade or publish.
        var info = await offerings.Editable(offeringId, LmsPermissions.Content, ct);
        var a = await Tracked(offeringId, assessmentId, ct);
        CheckRevision(a, input.Revision);
        if (a.QuizSpec is not null || a.PublishedUtc is null || !a.Active || !AssignmentPolicies.Configured(a, info.Term) ||
            a.CutoffUtc is not { } previous)
            throw LmsError.Conflict("فقط تکلیف فعال و منتشرشده با موعد معتبر قابل تمدید است.");
        var now = data.Now;
        var end = LmsError.Instant(input.DeadlineUtc);
        if (end <= previous || end <= now || end > info.Term.EndsUtc)
            throw LmsError.Invalid("مهلت جدید باید بعد از مهلت فعلی و زمان جاری و حداکثر تا پایان نیم‌سال باشد.");
        if (!AssignmentPolicies.ValidPenalty(input.Penalty, a.MaxScore))
            throw LmsError.Invalid("کسر نمره باید بین صفر و سقف پایه و حداکثر با دو رقم اعشار باشد.");
        var revision = new AssignmentExtension { AssessmentId = a.Id, InstructorId = access.ActorId,
            PreviousDeadlineUtc = AssignmentPolicies.Deadline(a) ?? previous, DeadlineUtc = end,
            Penalty = input.Penalty, RecordedUtc = now };
        a.CutoffUtc = end;
        if (a.VisibleUntilUtc is { } priorVisibility && priorVisibility < end) a.VisibleUntilUtc = end;
        a.ExtensionPenalty = input.Penalty;
        a.Revision = revision.Id;
        data.Db.Add(revision);
        return await data.Finish(tx, revision.Id, a.Id, ct);
    }

    public async Task<Guid> SaveTemplateAsync(AssignmentTemplateInput input, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        await access.AsTeacher(LmsPermissions.Template, ct);
        var title = StudioDocuments.StampTitle(input.Title, data.Now);
        ScoreAndAttempts(input.MaxScore, input.MaxAttempts);
        var id = Guid.NewGuid();
        var family = id;
        var number = 1;
        if (input.PreviousVersionId is { } previousId)
        {
            var previous = await OwnVersion(previousId, ct);
            var owner = access.ActorId;
            if (await data.Read<AssignmentTemplateVersion>().AnyAsync(v => v.FamilyId == previous.FamilyId &&
                v.OwnerId == owner && v.Number > previous.Number, ct))
                throw LmsError.Conflict("نسخهٔ تازه‌تری ثبت شده است؛ جدیدترین نسخه را باز کنید.");
            family = previous.FamilyId;
            number = checked(previous.Number + 1);
        }
        var prompt = RichBody.Text(input.Prompt, 16000);
        if (RichBody.IntroducesImages(prompt)) await access.AsTeacher(LmsPermissions.LessonUpload, ct);
        data.Db.Add(new AssignmentTemplateVersion { Id = id, FamilyId = family, OwnerId = access.ActorId, Number = number,
            Title = title, Prompt = prompt,
            Rubric = LmsError.Text(input.Rubric, 8000, true), MaxAttempts = input.MaxAttempts, MaxScore = input.MaxScore, CreatedUtc = data.Now });
        return await data.Finish(tx, id, id, ct);
    }

    private async Task<AssignmentTemplateVersion> OwnVersion(Guid id, CancellationToken ct)
    {
        await access.AsTeacher(LmsPermissions.Template, ct);
        var owner = access.ActorId;
        return await data.Read<AssignmentTemplateVersion>().SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == owner, ct)
            ?? throw LmsError.Missing();
    }

    private async Task<Assessment> Tracked(Guid offeringId, Guid id, CancellationToken ct)
        => await data.Db.Set<Assessment>().SingleOrDefaultAsync(a => a.OfferingId == offeringId && a.Id == id, ct) ?? throw LmsError.Missing();

    private static void CheckRevision(Assessment a, Guid? revision)
    {
        if (a.Revision != revision) throw LmsError.Conflict("دادهٔ تکلیف تغییر کرده است؛ دوباره آن را بارگیری کنید.");
    }

    private static void ScoreAndAttempts(decimal maxScore, int maxAttempts)
    {
        if (maxScore is <= 0 or > 1000 || decimal.Round(maxScore, 2) != maxScore || maxAttempts is < 1 or > 20)
            throw LmsError.Invalid("سقف نمره یا تعداد تلاش‌ها معتبر نیست.");
    }
}
