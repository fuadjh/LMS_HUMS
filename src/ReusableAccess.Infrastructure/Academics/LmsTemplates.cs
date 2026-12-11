using Microsoft.EntityFrameworkCore;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class LmsOfferings
{
    public async Task<TemplateRow[]> TemplatesAsync(CancellationToken ct)
    {
        await access.AsTeacher(LmsPermissions.Template, ct);
        return await (from t in data.Read<CourseTemplate>() join v in data.Read<TemplateVersion>() on t.Id equals v.TemplateId
                      where t.OwnerId == access.ActorId && t.Active orderby v.CreatedUtc descending, v.Number descending, v.Edition descending, v.Id
                      select new TemplateRow(t.Id, t.CourseId, v.Id, v.Number, v.DisplayTitle ?? t.Title, v.CreatedUtc, v.Edition)).Take(500).ToArrayAsync(ct);
    }

    public async Task<StudioBank> OfferingTemplateOptionsAsync(Guid offeringId, string? search, int page, CancellationToken ct)
    {
        var info = await access.Offering(offeringId, ct);
        await access.AsTeaching(info, LmsPermissions.Template, ct);
        return await studioTemplates.BankForCourse(info.Course.Id, search, page, ct);
    }

    public async Task<Guid> SaveTemplateAsync(Guid offeringId, TemplateSave input, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        var info = await access.Offering(offeringId, ct);
        await access.AsTeaching(info, LmsPermissions.Template, ct); // source is readable even after the term closes
        if (input.ExpectedOfferingRevision is { } expectedOffering) StudioTemplates.RequireRevision(info.Offering.Revision, expectedOffering);
        if (input.UpdateCurrent && (input.TemplateId is null || input.ExpectedTemplateRevision is null))
            throw LmsError.Invalid("برای به‌روزرسانی، نسخهٔ جاری یک الگوی موجود را دوباره انتخاب کنید.");
        var title = StudioDocuments.StampTitle(input.Title, data.Now);
        var template = input.TemplateId is { } id ? await studioTemplates.Own(id, true, ct)
            : new CourseTemplate { OwnerId = access.ActorId, CourseId = info.Course.Id, Title = title, Active = true };
        if (template.CourseId != info.Course.Id) throw LmsError.Missing();
        if (input.ExpectedTemplateRevision is { } expectedTemplate) StudioTemplates.RequireRevision(template.Revision, expectedTemplate);
        var content = (await ChapterRows(offeringId, null, true, data.Now, ct)).Where(x => x.Active).ToArray();
        if (content.Length == 0) throw LmsError.Conflict("ارائه فصل فعال برای ذخیره ندارد.");

        // Follow only an immutable source from this family, whether restored simply or via scheduling.
        StudioContent? prior = null;
        if (input.TemplateId.HasValue)
        {
            var source = info.Offering.RestoredTemplateVersionId is { } sourceId
                ? await data.Read<TemplateVersion>().SingleOrDefaultAsync(v => v.Id == sourceId && v.TemplateId == template.Id, ct)
                : await (from d in data.Read<OfferingScheduleDraft>() join v in data.Read<TemplateVersion>() on d.TemplateVersionId equals v.Id
                         where d.OfferingId == offeringId && d.State == ScheduleDraftState.Applied && v.TemplateId == template.Id
                         select v).SingleOrDefaultAsync(ct);
            if (source is not null) prior = StudioDocuments.Read(source).Content;
        }
        var chapterIds = content.Select(c => c.Id).ToArray();
        var stableChapters = await data.Read<Chapter>().Where(c => chapterIds.Contains(c.Id))
            .Select(c => new { c.Id, Key = c.StableChapterId ?? c.Id }).ToDictionaryAsync(c => c.Id, c => c.Key, ct);
        var lessonIds = content.SelectMany(c => c.Lessons).Where(l => l.Active).Select(l => l.Id).ToArray();
        var resources = (await data.Read<LearningMaterial>().Where(m => lessonIds.Contains(m.LessonId) && !m.Removed)
            .OrderBy(m => m.Position).ThenBy(m => m.Key).ToArrayAsync(ct)).ToLookup(m => m.LessonId);
        var lessonKeys = await data.Read<Lesson>().Where(l => lessonIds.Contains(l.Id))
            .Select(l => new { l.Id, Key = l.StableLessonId ?? l.Id, l.FeaturedMaterialKey }).ToDictionaryAsync(l => l.Id, ct);
        StudioChapter Convert(ChapterRow chapter)
        {
            var stored = prior?.Chapters.FirstOrDefault(c => c.Key == chapter.TemplateItemKey);
            var lessons = chapter.Lessons.Where(l => l.Active).Select(l =>
            {
                var previous = stored?.Lessons.FirstOrDefault(x => x.Key == l.TemplateItemKey);
                var key = previous?.Key ?? lessonKeys[l.Id].Key;
                return new StudioLesson(key, l.Title, l.Summary, l.Body, l.Position, previous?.StartDay, previous?.EndDay,
                    l.Files.Select(f => f.Id).ToArray(), l.CoverMediaId,
                    resources[l.Id].Select(m => new StudioResource(m.Key, m.Kind, m.Title, m.Description, m.Body, m.Alt, m.MediaId, m.CoverId, m.SubtitleFa, m.SubtitleEn, m.InlineImageId)).ToArray(),
                    lessonKeys[l.Id].FeaturedMaterialKey);
            }).ToArray();
            return new(stored?.Key ?? stableChapters[chapter.Id], chapter.Title, chapter.Position, stored?.StartDay, stored?.EndDay, lessons, [], chapter.Summary);
        }

        if (input.TemplateId is null) data.Db.Add(template);
        var copyContent = new StudioContent(content.Select(Convert).ToArray());
        template.Title = title;
        var version = await studioTemplates.Append(template, copyContent, ct, input.UpdateCurrent);
        return await data.Finish(tx, version.Id, version.Id, ct);
    }

    public async Task<bool> ApplyTemplateAsync(Guid offeringId, TemplateApply input, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        var info = await Editable(offeringId, LmsPermissions.Template, ct);
        await access.AsTeaching(info, LmsPermissions.Content, ct);
        if (input.ExpectedOfferingRevision is { } expected) StudioTemplates.RequireRevision(info.Offering.Revision, expected);
        var (template, version) = await studioTemplates.Version(input.VersionId, info.Course.Id, ct);
        if (await data.Read<Chapter>().AnyAsync(x => x.OfferingId == offeringId, ct))
            throw LmsError.Conflict("استفاده از قالب فقط برای ارائه‌ای بدون فصل مجاز است؛ محتوای موجود جایگزین نمی‌شود.");
        var (_, snapshot, _, _) = StudioDocuments.Read(version);
        var draft = StudioDocuments.WithoutAssessments(snapshot);
        if (draft.Chapters.Length == 0) throw LmsError.Conflict("این نسخه فصلی برای بازیابی ندارد.");
        await studioTemplates.VerifyMedia(template, draft, ct);
        materializer.Add(offeringId, draft, null, null); // Legacy operation copies structure only; no dates or publication.
        var o = await data.Find<Offering>(offeringId, ct);
        o.RestoredTemplateVersionId = version.Id;
        o.Revision = Guid.NewGuid();
        return await data.Finish(tx, true, offeringId, ct);
    }
}
