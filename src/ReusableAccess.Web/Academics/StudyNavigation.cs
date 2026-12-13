using ReusableAccess.Contracts;

namespace ReusableAccess.Web.Academics;

/// <summary>Navigation targets from the curriculum already filtered by the server for this viewer.</summary>
public sealed record StudyNavigation(StudyNavigation.Target? PreviousLesson, StudyNavigation.Target? PreviousChapter,
    StudyNavigation.Target? NextChapter, StudyNavigation.Target? NextLesson)
{
    public sealed record Target(Guid LessonId, string Title);

    public static StudyNavigation For(LearningChapterRow[]? chapters, Guid lessonId)
    {
        var visible = (chapters ?? []).Where(c => !c.Removed && c.Lessons.Length > 0).ToArray();
        for (var c = 0; c < visible.Length; c++)
        {
            var lessons = visible[c].Lessons;
            var l = Array.FindIndex(lessons, x => x.Id == lessonId);
            if (l < 0) continue;
            return new(
                l > 0 ? new(lessons[l - 1].Id, lessons[l - 1].Title) : null,
                c > 0 ? new(visible[c - 1].Lessons[0].Id, visible[c - 1].Title) : null,
                c + 1 < visible.Length ? new(visible[c + 1].Lessons[0].Id, visible[c + 1].Title) : null,
                l + 1 < lessons.Length ? new(lessons[l + 1].Id, lessons[l + 1].Title) : null);
        }
        return new(null, null, null, null);
    }
}
