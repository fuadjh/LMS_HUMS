using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Web.Academics;
using Assert = Xunit.Assert;

namespace ReusableAccess.Web.Tests;

public sealed class StudyNavigationTests
{
    [Fact]
    public void LessonNavigationStaysWithinChapterAndChapterNavigationOpensItsFirstLesson()
    {
        var first = Lesson("فصل اول یک"); var second = Lesson("فصل اول دو");
        var left = Lesson("فصل دوم یک"); var middle = Lesson("فصل دوم دو"); var right = Lesson("فصل دوم سه");
        var next = Lesson("فصل سوم یک");
        var nav = StudyNavigation.For([Chapter("اول", first, second), Chapter("دوم", left, middle, right), Chapter("سوم", next)], middle.Id);
        Assert.Equal(left.Id, nav.PreviousLesson!.LessonId);
        Assert.Equal(right.Id, nav.NextLesson!.LessonId);
        Assert.Equal(new StudyNavigation.Target(first.Id, "اول"), nav.PreviousChapter);
        Assert.Equal(new StudyNavigation.Target(next.Id, "سوم"), nav.NextChapter);
    }

    [Fact]
    public void EmptyAndRemovedChaptersAreSkippedAndEdgesDoNotWrap()
    {
        var a = Lesson("الف"); var b = Lesson("ب");
        LearningChapterRow[] chapters = [Chapter("اول", a), Chapter("خالی"), Chapter("حذف‌شده", Lesson("حذف")) with { Removed = true }, Chapter("آخر", b)];
        var first = StudyNavigation.For(chapters, a.Id);
        Assert.Null(first.PreviousLesson);
        Assert.Null(first.PreviousChapter);
        Assert.Null(first.NextLesson);
        Assert.Equal(b.Id, first.NextChapter!.LessonId);
        var last = StudyNavigation.For(chapters, b.Id);
        Assert.Equal(a.Id, last.PreviousChapter!.LessonId);
        Assert.Null(last.NextChapter);
        Assert.Null(last.NextLesson);
    }

    [Fact]
    public void ADeletedOrUnknownStudyRouteHasNoNavigationTargets()
    {
        var lesson = Lesson("حذف شده");
        Assert.Equal(new StudyNavigation(null, null, null, null), StudyNavigation.For([Chapter("پنهان", lesson) with { Removed = true }], lesson.Id));
        Assert.Equal(new StudyNavigation(null, null, null, null), StudyNavigation.For(null, lesson.Id));
    }

    private static LearningLessonRow Lesson(string title) => new(Guid.NewGuid(), 1, title, null, false, false, 0,
        new LearningThumbnail(LearningKind.Text), null, null, null);

    private static LearningChapterRow Chapter(string title, params LearningLessonRow[] lessons) =>
        new(Guid.NewGuid(), 1, title, null, true, false, false, null, null, lessons);
}
