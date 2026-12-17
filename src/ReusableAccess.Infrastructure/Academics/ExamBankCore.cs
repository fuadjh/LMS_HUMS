using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;

namespace Hums.ExamBank;

public enum ExamMode { Printed = 1, Electronic = 2 }
public enum Difficulty { Easy = 1, Medium = 2, Hard = 3, VeryHard = 4 }
public enum ExamRole { FacultyExamOffice = 1, ExamCenter = 2 }
public enum ExamStage { Draft = 1, AtFaculty = 2, AtCenter = 3, Returned = 4, Finalized = 5, Cancelled = 6 }
public readonly record struct BankOwner(Guid TeacherId, Guid CourseId);
public sealed record ExamScope(Guid ExamId, Guid OfferingId, BankOwner Owner, Guid FacultyId,
    Guid QuestionVersionId, ExamStage Stage, Guid? ApprovedQuestionVersionId, bool RoutedToCenter);
public sealed record ExamGrant(ExamRole Role, Guid FacultyId);
// Construct these from authoritative storage, never from the request body, claims alone, or the UI.
public sealed record Actor(Guid Id, bool Active, bool TeacherCanManageBank, IReadOnlySet<Guid> AllowedBankCourses,
    IReadOnlyCollection<ExamGrant> ActiveGrants);
public static class ExamAccess
{
    public static bool CanManageBank(Actor a, BankOwner owner) => a.Active && a.Id != Guid.Empty &&
        owner.TeacherId == a.Id && owner.CourseId != Guid.Empty && a.TeacherCanManageBank && a.AllowedBankCourses.Contains(owner.CourseId);

    private static bool HasScope(Actor a, ExamScope e, ExamRole role) => a.Active && a.Id != Guid.Empty &&
        e.ExamId != Guid.Empty && e.OfferingId != Guid.Empty && e.FacultyId != Guid.Empty &&
        a.ActiveGrants.Any(g => g.Role == role && g.FacultyId == e.FacultyId);

    // Conservative initial policy: key of the current finalized version only, still to be confirmed by HUMS.
    public static bool CanReadOfficeKey(Actor a, ExamScope e) => HasScope(a,e,ExamRole.FacultyExamOffice) && IsApproved(e);
    public static bool CanReadCenterVersion(Actor a, ExamScope e) => HasScope(a,e,ExamRole.ExamCenter) &&
        e.RoutedToCenter && e.QuestionVersionId != Guid.Empty && (e.Stage == ExamStage.AtCenter || IsApproved(e));
    public static bool CanExportCenterWord(Actor a, ExamScope e) => CanReadCenterVersion(a,e) && IsApproved(e);
    private static bool IsApproved(ExamScope e) => e.Stage == ExamStage.Finalized &&
        e.QuestionVersionId != Guid.Empty && e.ApprovedQuestionVersionId == e.QuestionVersionId;
}

// Text-profile DTO; the LMS adapter must validate/render its rich document model separately.
// Use classes (not records) for sensitive values to avoid synthesized ToString displaying content.
public sealed class QuestionContent(
    string stem, IReadOnlyList<string?> optionSlots, string? title = null, int? seconds = null,
    string? scenario = null, string? source = null, string? explanation = null)
{
    public string Stem { get; } = stem;
    public IReadOnlyList<string?> OptionSlots { get; } = Array.AsReadOnly(optionSlots.ToArray());
    public string? Title { get; } = title;
    public int? Seconds { get; } = seconds;
    public string? Scenario { get; } = scenario;
    public string? Source { get; } = source;
    public string? Explanation { get; } = explanation;
}
public static class McqRules
{
    public const int DefaultOptionCount = 4;
    public static void Validate(QuestionContent content, int correctOption, Difficulty? difficulty)
    {
        ArgumentNullException.ThrowIfNull(content);
        // Keep option slots including vacant trailing slots; option numbers in the external format are one based.
        if (string.IsNullOrWhiteSpace(content.Stem) || content.Stem.Length > 12_000 ||
            content.OptionSlots.Count is < DefaultOptionCount or > 20 ||
            content.OptionSlots.Count(x => !string.IsNullOrWhiteSpace(x)) < 2 ||
            content.OptionSlots.Any(x => x?.Length > 4_000) ||
            correctOption < 1 || correctOption > content.OptionSlots.Count ||
            string.IsNullOrWhiteSpace(content.OptionSlots[correctOption-1]) ||
            content.Title?.Length > 500 || content.Scenario?.Length > 12_000 ||
            content.Source?.Length > 4_000 || content.Explanation?.Length > 12_000 || content.Seconds is <= 0 ||
            (difficulty.HasValue && !Enum.IsDefined(difficulty.Value)))
            throw new ArgumentException("تنه، گزینه‌ها، کلید یا مشخصات سؤال معتبر نیست.");
    }
}

public sealed record ProtectedQuestion(Guid ItemId, BankOwner Owner, byte[] Body, byte[] Answer);
// A different purpose for bank/question body and bank/answer; snapshot cryptography uses a separate future purpose.
// Only the API service should hold the provider backed by the deployment's managed, persistent key ring.
public sealed class BankProtection(IDataProtectionProvider provider)
{
    public ProtectedQuestion Seal(Actor actor, BankOwner owner, Guid id, QuestionContent content, int answer, Difficulty? difficulty)
    {
        Require(actor, owner, id);
        McqRules.Validate(content, answer, difficulty);
        return new(id, owner, Protector(owner,id,"body").Protect(JsonSerializer.SerializeToUtf8Bytes(
            new Payload(content.Stem, content.OptionSlots.ToArray(), content.Title, content.Seconds,
                        content.Scenario, content.Source, content.Explanation, difficulty))),
            Protector(owner,id,"answer").Protect([(byte)answer]));
    }
    public (QuestionContent Content, int Answer, Difficulty? Difficulty) Open(Actor actor, ProtectedQuestion entry)
    {
        Require(actor, entry.Owner, entry.ItemId);
        var payload = JsonSerializer.Deserialize<Payload>(Protector(entry.Owner,entry.ItemId,"body").Unprotect(entry.Body))
            ?? throw new CryptographicException("رکورد سؤال معتبر نیست.");
        var answer = Protector(entry.Owner,entry.ItemId,"answer").Unprotect(entry.Answer);
        if (answer.Length != 1) throw new CryptographicException("رکورد کلید معتبر نیست.");
        var content = new QuestionContent(payload.Stem, payload.Options, payload.Title, payload.Seconds,
            payload.Scenario, payload.Source, payload.Explanation);
        McqRules.Validate(content, answer[0], payload.Difficulty);
        return (content, answer[0], payload.Difficulty);
    }
    private sealed class Payload(string stem, string?[] options, string? title, int? seconds,
        string? scenario, string? source, string? explanation, Difficulty? difficulty)
    {
        public string Stem { get; } = stem;
        public string?[] Options { get; } = options;
        public string? Title { get; } = title;
        public int? Seconds { get; } = seconds;
        public string? Scenario { get; } = scenario;
        public string? Source { get; } = source;
        public string? Explanation { get; } = explanation;
        public Difficulty? Difficulty { get; } = difficulty;
    }
    private static void Require(Actor actor, BankOwner owner, Guid id)
    {
        if (id == Guid.Empty || !ExamAccess.CanManageBank(actor,owner))
            throw new UnauthorizedAccessException("این بانک در محدودهٔ مجاز نیست.");
    }
    private IDataProtector Protector(BankOwner owner, Guid id, string part) => provider
        .CreateProtector("HUMS.LMS.ExamBank.v1")
        .CreateProtector(part).CreateProtector(owner.TeacherId.ToString("N",CultureInfo.InvariantCulture))
        .CreateProtector(owner.CourseId.ToString("N",CultureInfo.InvariantCulture)).CreateProtector(id.ToString("N",CultureInfo.InvariantCulture));
}

// Dedicated shape for office routes: no text, media pointer, bank ID or difficulty property.
public sealed class OfficeKeyLine(int questionNumber, int correctOptionNumber)
{
    public int QuestionNumber { get; } = questionNumber;
    public int CorrectOptionNumber { get; } = correctOptionNumber;
}

public static class QuestionOrder
{
    // Persist the new positions atomically with a revision check in the hosting repository.
    public static IReadOnlyList<Guid> Move(IReadOnlyList<Guid> ordered, Guid id, int direction)
    {
        if (direction is not (-1 or 1) || id == Guid.Empty || ordered.Any(x => x == Guid.Empty) ||
            ordered.Distinct().Count() != ordered.Count)
            throw new ArgumentException("ترتیب یا جهت جابه‌جایی معتبر نیست.");
        var result = ordered.ToArray();
        int index = Array.IndexOf(result,id);
        if (index < 0) throw new ArgumentException("سؤال در این فهرست نیست.");
        int next = index + direction;
        if (next >= 0 && next < result.Length)
            (result[index], result[next]) = (result[next], result[index]);
        return Array.AsReadOnly(result);
    }
}
