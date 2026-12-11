using System.Text.Json;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Infrastructure.Academics;

namespace ReusableAccess.Infrastructure.Tests.Academics;

public sealed class TeacherAiDraftTests
{
    private static SyllabusTopic Topic(string id, string? parent = null, string kind = "theory", int order = 1) =>
        new(id, parent, order, kind, "عنوان", "توضیح آموزشی", 2);
    private static SyllabusDocument Document(SyllabusTopic[] topics) => new(1,
        new("COURSE-CODE", "نام درس", "", "", "", 1, 1, 2, 2, "NOT_SENT", "NOT_SENT"), topics,
        [new("", "NOT_SENT")], [], []);

    [Fact]
    public void SubtreeIsOrderedAndTransferUsesLocalNumbersNotOriginalIds()
    {
        var topics = new[] { Topic("private-leaf", "private-child"), Topic("outside", kind: "practice"),
            Topic("private-child", "private-root"), Topic("private-root") };
        var selected = TeacherAiDraft.Scope(topics, "private-root");
        Assert.Equal(new[] { "private-root", "private-child", "private-leaf" }, selected.Select(t => t.Id));
        var json = TeacherAiDraft.Transfer(Document(topics), selected);
        Assert.DoesNotContain("private-", json);
        Assert.DoesNotContain("NOT_SENT", json);
        Assert.DoesNotContain("COURSE-CODE", json);
        using var parsed = JsonDocument.Parse(json);
        var sent = parsed.RootElement.GetProperty("topics");
        Assert.Equal(3, sent.GetArrayLength());
        Assert.Equal(2, sent[2].GetProperty("parent").GetInt32());
    }

    [Fact]
    public void OversizedScopeIsRejectedNotSilentlyTrimmed()
    {
        var topics = Enumerable.Range(1, 37).Select(n => Topic(n.ToString(), order: n)).ToArray();
        Assert.Throws<UseCaseException>(() => TeacherAiDraft.Transfer(Document(topics), topics));
        Assert.Single(TeacherAiDraft.Scope(topics, "37"));
    }

    [Fact]
    public void RejectsUnknownReferencesEmptyChaptersAndOverlongText()
    {
        var item = new TeacherAiLesson(" درسک ", "خلاصه", [1]);
        TeacherAiOutline Outline(TeacherAiLesson[] lessons) => new("معرفی", [new("فصل", "خلاصه", [1], lessons)]);
        Assert.Equal("درسک", TeacherAiDraft.Validate(Outline([item]), 1).Chapters[0].Lessons[0].Title);
        Assert.Throws<UseCaseException>(() => TeacherAiDraft.Validate(Outline([]), 1));
        Assert.Throws<UseCaseException>(() => TeacherAiDraft.Validate(Outline([item with { References = [2] }]), 1));
        Assert.Throws<UseCaseException>(() => TeacherAiDraft.Validate(Outline([item with { References = [1, 1] }]), 1));
        Assert.Throws<UseCaseException>(() => TeacherAiDraft.Validate(Outline([item with { Title = new string('a', 91) }]), 1));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<TeacherAiOutline>("{\"introduction\":\"x\",\"introduction\":\"y\",\"chapters\":[]}", TeacherAiDraft.Json));
    }
}
