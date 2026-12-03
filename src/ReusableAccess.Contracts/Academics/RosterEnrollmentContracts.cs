namespace ReusableAccess.Contracts;

public enum RosterEnrollmentState { Ready, Added, AlreadyEnrolled, PriorEnrollment, Rejected }

// Supply exactly one input. Full national IDs are accepted in POST bodies only and are never returned.
public sealed record RosterEnrollmentInput(string? NationalId = null, Guid? WorkbookId = null, string? Confirmation = null);
public sealed record RosterEnrollmentRow(int Line, string MaskedNationalId, string? StudentName, RosterEnrollmentState State, string? Detail = null);
public sealed record RosterEnrollmentResult(RosterEnrollmentRow[] Rows, string? Confirmation = null, DateTimeOffset? ValidUntilUtc = null);
