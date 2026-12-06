using Microsoft.EntityFrameworkCore;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed partial class LmsOfferings
{
    public async Task<bool> SaveTitleStyleAsync(Guid offeringId, OfferingTitleStyleEdit input, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        var info = await Editable(offeringId, LmsPermissions.Content, ct);
        var offering = await data.Find<Offering>(offeringId, ct);
        StudioTemplates.RequireRevision(offering.Revision, input.ExpectedRevision);
        var color = string.IsNullOrWhiteSpace(input.Color) ? null : input.Color.Trim().ToUpperInvariant();
        if (color is not null && !OfferingTitleStyle.IsColor(color)) throw LmsError.Invalid("رنگ باید در قالب #RRGGBB باشد.");
        if (!Enum.IsDefined(input.ImageAction) || (input.ImageAction == LearningCoverAction.Replace) != input.ImageId.HasValue)
            throw LmsError.Invalid("عملیات تصویر یا شناسهٔ تصویر معتبر نیست.");
        var image = offering.TitleCardImageId;
        if (input.ImageAction == LearningCoverAction.Remove) image = null;
        if (input.ImageAction == LearningCoverAction.Replace && input.ImageId is { } id)
        {
            await access.AsTeaching(info, LmsPermissions.LessonUpload, ct);
            var asset = await data.Read<Media>().SingleOrDefaultAsync(m => m.Id == id && m.Purpose == MediaPurpose.OfferingTitleImage &&
                m.OwnerId == access.ActorId && m.TargetId == offeringId, ct);
            if (asset is null || !LearningKinds.IsCover(asset.Extension) || !storage.Exists(id)) throw LmsError.Missing();
            image = id;
        }
        if (offering.TitleCardColor == color && offering.TitleCardImageId == image) return true;
        offering.TitleCardColor = color;
        offering.TitleCardImageId = image;
        offering.Revision = Guid.NewGuid();
        return await data.Finish(tx, true, offering.Id, ct);
    }
}
