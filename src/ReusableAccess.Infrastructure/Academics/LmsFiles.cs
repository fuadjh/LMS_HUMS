using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using ReusableAccess.Application.Academics;
using ReusableAccess.Application.Errors;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;
using ReusableAccess.Domain.Identity;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class LmsFiles(LmsData data, LmsAccess access, LmsEnrollments enrollments, LmsGrading grading,
    LmsUploadPolicies policies, LmsPrivateStorage storage, IHttpContextAccessor http, CourseDiscussionAccess discussion) : ILmsFileTransport
{
    internal bool Exists(Guid id) => storage.Exists(id);
    internal Stream Open(Media m)
    {
        var path = storage.FilePath(m.Id);
        try
        {
            var share = LmsVoiceRetention.IsVoice(m.Purpose) ? FileShare.Read | FileShare.Delete : FileShare.Read;
            return new FileStream(path, FileMode.Open, FileAccess.Read, share, 65536, FileOptions.Asynchronous);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { throw LmsError.Missing(); }
    }
    internal static bool Allowed(MediaPurpose purpose, string ext) => purpose switch
    {
        MediaPurpose.InstructorAvatar or MediaPurpose.StudentAvatar or MediaPurpose.TemplateCover => ext is ".jpg" or ".jpeg" or ".png",
        MediaPurpose.LessonMaterial or MediaPurpose.TemplateMaterial => ext is ".mp4" or ".pdf" or ".docx" or ".jpg" or ".jpeg" or ".png" or ".xlsx",
        MediaPurpose.StudentAssignmentVoice or MediaPurpose.TeacherAssignmentVoice or MediaPurpose.DiscussionVoice => ext == ".wav",
        MediaPurpose.Submission or MediaPurpose.AssignmentPrompt => ext is ".pdf" or ".docx" or ".jpg" or ".jpeg" or ".png" or ".mp4" or ".xlsx",
        MediaPurpose.CurriculumCover or MediaPurpose.OfferingTitleImage => LearningKinds.IsCover(ext),
        MediaPurpose.CurriculumFile => LearningKinds.FromExtension(ext) != LearningKind.LegacyFile,
        MediaPurpose.RosterExcel or MediaPurpose.OfferingRosterExcel or MediaPurpose.CourseSyllabusExcel => ext == ".xlsx", _ => false
    };
    internal async Task<UploadTicket> Start(UploadStart input, CancellationToken ct)
    {
        await using var tx = await data.Transaction(ct);
        await access.Load(ct);
        // Record only metadata; never trust browser content type or reported bytes for validation.
        var (name, ext) = Name(input.Name);
        if (LmsVoiceRetention.IsVoice(input.Purpose) && ext == ".wav")
            name = input.Purpose == MediaPurpose.StudentAssignmentVoice ? "پاسخ صوتی.wav" : "بازخورد صوتی.wav";
        var now = data.Now;
        var cutoff = now.AddHours(-1);
        var actorId = access.ActorId;
        if (await data.Read<UploadAttempt>().CountAsync(x => x.ActorId == actorId && x.CreatedUtc >= cutoff, ct) >= 80)
            throw new UseCaseException(429, "تعداد تلاش‌های ارسال در ساعت بیش از حد مجاز است.");
        var limit = await policies.Limit(input.Purpose, ct);
        var c = http.HttpContext;
        var attempt = new UploadAttempt { ActorId = access.ActorId, TargetId = input.TargetId, Purpose = input.Purpose, Name = name, Extension = ext,
            ReportedBytes = input.Bytes, CreatedUtc = now, UpdatedUtc = now, State = UploadState.Pending,
            Ip = c?.Connection.RemoteIpAddress?.ToString(), Correlation = OperationalAudit.SafeCorrelation(c?.TraceIdentifier) };
        try
        {
            await Authorize(input.Purpose, input.TargetId, ct);
            if (input.Bytes <= 0 || input.Bytes > limit) { attempt.State = UploadState.Rejected; attempt.Code = "reported-size"; }
            else if (!Allowed(input.Purpose, ext)) { attempt.State = UploadState.Rejected; attempt.Code = "file-type"; }
            else _ = storage.Root;
        }
        catch (UseCaseException e)
        {
            attempt.State = UploadState.Rejected;
            attempt.Code = e.StatusCode switch { 401 or 403 or 404 => "access", 409 => "state", 503 => "storage-unconfigured", _ => "invalid" };
        }
        data.Db.Add(attempt);
        return await data.Finish(tx, new UploadTicket(attempt.Id, attempt.State, attempt.Code, limit), attempt.Id, ct);
    }

    private async Task Authorize(MediaPurpose purpose, Guid targetId, CancellationToken ct)
    {
        switch (purpose)
        {
            case MediaPurpose.InstructorAvatar:
                await access.AsTeacher(LmsPermissions.OwnAvatar, ct);
                if (targetId != access.ActorId) throw LmsError.Missing(); break;
            case MediaPurpose.StudentAvatar:
                await access.AsStudent(LmsPermissions.OwnAvatar, ct);
                if (targetId != access.ActorId) throw LmsError.Missing(); break;
            case MediaPurpose.LessonMaterial:
                var l = await enrollments.LessonInfo(targetId, ct);
                await access.AsTeaching(l.Info, LmsPermissions.LessonUpload, ct);
                await access.AsTeaching(l.Info, LmsPermissions.Content, ct);
                LmsData.Open(l.Info.Term, data.Now);
                LmsOfferings.RequireDraft(l.Chapter);
                if (!l.Info.Offering.Active || !l.Chapter.Active || !l.Lesson.Active) throw LmsError.Conflict("درسک یا ارائه غیرفعال است.");
                if (await data.Read<LessonFile>().CountAsync(x => x.LessonId == targetId, ct) >= 16)
                    throw LmsError.Conflict("حداکثر ۱۶ فایل برای یک درسک.");
                break;
            case MediaPurpose.TemplateMaterial:
            case MediaPurpose.TemplateCover:
                await access.AsTeacher(LmsPermissions.Template, ct);
                await access.AsTeacher(LmsPermissions.LessonUpload, ct);
                var owner = access.ActorId;
                if (!await data.Read<CourseTemplate>().AnyAsync(t => t.Id == targetId && t.OwnerId == owner && t.Active, ct))
                    throw LmsError.Missing();
                var since = data.Now.AddDays(-1);
                if (await data.Read<Media>().CountAsync(f => f.OwnerId == owner && f.TargetId == targetId && f.CreatedUtc >= since &&
                    (f.Purpose == MediaPurpose.TemplateMaterial || f.Purpose == MediaPurpose.TemplateCover), ct) >= 64)
                    throw LmsError.Conflict("سقف ارسال روزانهٔ فایل برای این قالب تکمیل شده است.");
                break;
            case MediaPurpose.CurriculumFile:
            case MediaPurpose.CurriculumCover:
                var info = await access.Offering(targetId, ct);
                await access.AsTeaching(info, LmsPermissions.LessonUpload, ct);
                await access.AsTeaching(info, LmsPermissions.Content, ct);
                LmsData.Open(info.Term, data.Now);
                if (!info.Offering.Active) throw LmsError.Conflict("ارائه بایگانی است.");
                break;
            case MediaPurpose.OfferingTitleImage:
                {
                    var titleTarget = await access.Offering(targetId, ct);
                    await access.AsTeaching(titleTarget, LmsPermissions.LessonUpload, ct);
                    await access.AsTeaching(titleTarget, LmsPermissions.Content, ct);
                    LmsData.Open(titleTarget.Term, data.Now);
                    if (!titleTarget.Offering.Active) throw LmsError.Conflict("ارائه بایگانی است.");
                    break;
                }
            case MediaPurpose.AssignmentPrompt:
                var assignment = await grading.Find(targetId, ct);
                await access.AsTeaching(assignment.Offering, LmsPermissions.Teach, ct);
                await access.AsTeaching(assignment.Offering, LmsPermissions.Content, ct);
                await access.AsTeaching(assignment.Offering, LmsPermissions.LessonUpload, ct);
                LmsData.Open(assignment.Offering.Term, data.Now);
                if (!assignment.Offering.Offering.Active || !assignment.Assessment.Active || assignment.Assessment.PublishedUtc is not null ||
                    assignment.Assessment.QuizSpec is not null || await data.Read<Submission>().AnyAsync(x => x.AssessmentId == targetId, ct))
                    throw LmsError.Conflict("فقط پیش‌نویس فعالِ تکلیف متنی، پیش از انتشار، پیوست صورت تکلیف می‌پذیرد.");
                var stagingSince = data.Now.AddDays(-1);
                if (await data.Read<Media>().CountAsync(x => x.OwnerId == access.ActorId && x.TargetId == targetId &&
                    x.Purpose == MediaPurpose.AssignmentPrompt && x.CreatedUtc >= stagingSince &&
                    !data.Read<AssignmentPromptFile>().Any(link => link.MediaId == x.Id), ct) >= 16)
                    throw LmsError.Conflict("سقف فایل‌های موقت صورت تکلیف تکمیل شده است؛ فایل‌های استفاده‌نشده را کنار بگذارید.");
                break;
            case MediaPurpose.Submission:
                {
                    var i = await grading.Find(targetId, ct);
                    if (i.Assessment.QuizSpec is not null) throw LmsError.Invalid("آزمون پاسخ گزینه‌ای دارد و پیوست نمی‌پذیرد.");
                    _ = await grading.CheckSubmission(i, data.Now, LmsPermissions.SubmissionUpload, ct);
                    await access.AsStudent(LmsPermissions.Submit, ct);
                    var cutoff = data.Now.AddHours(-8);
                    if (await data.Read<Media>().CountAsync(x => x.OwnerId == access.ActorId && x.TargetId == targetId && x.Purpose == MediaPurpose.Submission && x.CreatedUtc >= cutoff &&
                            !data.Read<SubmissionFile>().Any(f => f.MediaId == x.Id), ct) >= UploadLimits.AttachmentMaxFiles)
                        throw LmsError.Conflict("حداکثر ۸ فایل انتخاب‌شده و ثبت‌نشده؛ ابتدا تلاش را ثبت کنید.");
                    break;
                } 
            case MediaPurpose.DiscussionVoice:
            {
                var view = await DiscussionView(targetId, ct);
                if (!await discussion.CanReadAndMayPost(targetId, view, ct)) throw LmsError.Denied();
                await CheckVoiceStaging(purpose, targetId, ct);
                break;
            }
            case MediaPurpose.StudentAssignmentVoice:
            {
                var i = await grading.Find(targetId, ct);
                LmsGrading.DemandVoiceAssignment(i.Assessment);
                await access.AsStudent(LmsPermissions.Submit, ct);
                _ = await grading.CheckSubmission(i, data.Now, LmsPermissions.SubmissionUpload, ct);
                await CheckVoiceStaging(purpose, targetId, ct);
                break;
            }
            case MediaPurpose.TeacherAssignmentVoice:
            {
                var (_, i, e) = await grading.FindAttempt(targetId, ct);
                await access.AsTeaching(i.Offering, LmsPermissions.Teach, ct);
                await grading.GradeRead(i.Offering, ct);
                LmsData.Open(i.Offering.Term, data.Now);
                LmsGrading.DemandVoiceAssignment(i.Assessment);
                if (!i.Offering.Offering.Active || e.Status != EnrollmentStatus.Active)
                    throw LmsError.Conflict("ثبت‌نام یا ارائه فعال نیست.");
                await CheckVoiceStaging(purpose, targetId, ct);
                break;
            }
            case MediaPurpose.OfferingRosterExcel:
                var offering = await access.Offering(targetId, ct);
                if (!access.CanAddToRoster(offering, "teacher", workbook: true) && !access.CanAddToRoster(offering, "admin", workbook: true))
                    throw LmsError.Missing();
                LmsAccess.DemandRosterEnrollmentWindow(offering, data.Now);
                break;
            case MediaPurpose.CourseSyllabusExcel:
                await CourseSyllabi.Demand(data, access, targetId, LmsPermissions.Import, true, ct);
                break;
            case MediaPurpose.RosterExcel:
                await access.AsEducation(LmsPermissions.Import, ct);
                var c = await access.Cohorts().SingleOrDefaultAsync(x => x.Id == targetId, ct);
                if (c is not null)
                {
                    if (!c.Active) throw LmsError.Missing();
                    access.DemandScope(LmsPermissions.Import, c.FacultyId, c.MajorId); break;
                }
                var m = await data.Read<Major>().SingleOrDefaultAsync(x => x.Id == targetId && x.Active, ct) ?? throw LmsError.Missing();
                access.DemandScope(LmsPermissions.Import, m.FacultyId, m.Id); break;
            default: throw LmsError.Invalid("مصرف فایل نامعتبر است.");
        }
    }
    private async Task<string> DiscussionView(Guid offering, CancellationToken ct)
    {
        var info = await access.Offering(offering, ct);
        return access.HasTeacher(LmsPermissions.Teach) && (info.Offering.LeadId == access.ActorId ||
            await access.CoAssignment(offering, ct) != null) ? "teacher" : "student";
    }
    private async Task CheckVoiceStaging(MediaPurpose purpose, Guid targetId, CancellationToken ct)
    {
        if (await data.Read<Media>().CountAsync(x => x.OwnerId == access.ActorId && x.TargetId == targetId && x.Purpose == purpose &&
                !data.Read<SubmissionFile>().Any(f => f.MediaId == x.Id) &&
                !data.Read<AssessmentGrade>().Any(g => g.VoiceId == x.Id) &&
                !data.Read<CourseDiscussionMessage>().Any(g => g.VoiceId == x.Id), ct) >= 4)
            throw LmsError.Conflict("سقف ویس موقت تکمیل شده است؛ فایل‌های استفاده‌نشده پس از ۲۴ ساعت پاک می‌شوند.");
    }
    public async Task<FileRow> ReceiveAsync(Guid trackingId, Stream source, long? contentLength, CancellationToken ct)
    {
        await access.Load(ct);
        var owner = access.ActorId;
        var attempt = await data.Read<UploadAttempt>().SingleOrDefaultAsync(x => x.Id == trackingId && x.ActorId == owner, ct) ?? throw LmsError.Missing();
        if (attempt.State == UploadState.Stored)
        {
            var existing = await data.Read<Media>().SingleOrDefaultAsync(x => x.Id == trackingId, ct)
                ?? throw LmsError.Conflict("فایل موقت منقضی شده است؛ دوباره ثبت کنید.");
            return new(existing.Id, existing.Name, existing.Bytes, existing.Extension);
        }
        var latest = data.Now;
        var min = latest.AddMinutes(-30);
        var receiveIp = http.HttpContext?.Connection.RemoteIpAddress?.ToString();
        var receiveTrace = OperationalAudit.SafeCorrelation(http.HttpContext?.TraceIdentifier);
        var taken = await data.Db.Set<UploadAttempt>().Where(x => x.Id == trackingId && x.State == UploadState.Pending && x.CreatedUtc >= min)
            .ExecuteUpdateAsync(q => q.SetProperty(x => x.State, UploadState.Receiving).SetProperty(x => x.UpdatedUtc, latest)
                .SetProperty(x => x.Ip, x => receiveIp ?? x.Ip).SetProperty(x => x.Correlation, x => receiveTrace ?? x.Correlation), ct);
        if (taken != 1) throw LmsError.Conflict("کد پیگیری منقضی یا قبلاً مصرف شده است.");
        data.Resource(trackingId);
        var received = 0L; string? temp = null;
        var errorCode = "transfer-error";
        try
        {
            var limit = await policies.Limit(attempt.Purpose, ct);
            if (attempt.ReportedBytes <= 0 || attempt.ReportedBytes > limit)
            {
                errorCode = "current-limit";
                throw new UseCaseException(413, "فایل از سقف فعلی بارگذاری بزرگ‌تر است.");
            }
            if (contentLength is { } len && len != attempt.ReportedBytes)
            {
                errorCode = "length-header";
                throw new UseCaseException(413, "حجم بدنه با حجم اعلامی سازگار نیست.");
            }
            errorCode = "access-or-state";
            await Authorize(attempt.Purpose, attempt.TargetId, ct);
            errorCode = "storage-error";
            Directory.CreateDirectory(storage.Root);
            temp = storage.TempPath(trackingId);
            var buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                await using var f = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous);
                while (true)
                {
                    errorCode = "transfer-error";
                    var n = await source.ReadAsync(buffer.AsMemory(0, 65536), ct);
                    if (n == 0) break;
                    received += n;
                    if (received > attempt.ReportedBytes || received > limit)
                    {
                        errorCode = "received-size";
                        throw new UseCaseException(413, "حجم واقعی فایل بیش از حجم اعلامی یا سقف است.");
                    }
                    errorCode = "storage-error";
                    await f.WriteAsync(buffer.AsMemory(0, n), ct);
                }
                await f.FlushAsync(ct);
            }
            finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
            errorCode = "received-length";
            if (received != attempt.ReportedBytes) throw LmsError.Invalid("حجم واقعی و اعلامی یکسان نیست.");
            errorCode = "signature";
            if (!(LmsVoiceRetention.IsVoice(attempt.Purpose) ? ValidVoice(temp) : ValidSignature(temp, attempt.Extension)) ||
                (attempt.Purpose == MediaPurpose.TemplateCover && !CoverDimensions.Valid(temp, attempt.Extension)) ||
                ((attempt.Purpose is MediaPurpose.CurriculumFile or MediaPurpose.CurriculumCover or MediaPurpose.OfferingTitleImage) &&
                 LearningKinds.FromExtension(attempt.Extension) == LearningKind.Image && !LearningImageEnvelope.Valid(temp, attempt.Extension)))
                throw LmsError.Invalid("ساختار فایل یا ابعاد کاور با نوع مجاز سازگار نیست.");
            errorCode = "commit-unconfirmed";
            // Re-check the resource after streaming (it could have closed/deactivated since registration).
            data.Db.ChangeTracker.Clear();
            await using var tx = await data.Transaction(ct);
            await access.Reload(ct);
            errorCode = "access-or-state";
            await Authorize(attempt.Purpose, attempt.TargetId, ct);
            errorCode = "current-limit";
            if (received > await policies.Limit(attempt.Purpose, ct))
                throw new UseCaseException(413, "سقف بارگذاری در زمان انتقال تغییر کرده است.");
            errorCode = "commit-unconfirmed";
            var tracking = await data.Find<UploadAttempt>(trackingId, ct);
            if (tracking.State != UploadState.Receiving) throw LmsError.Conflict("این تلاش دیگر فعال نیست.");
            var media = new Media { Id = attempt.Id, Name = attempt.Name, Extension = attempt.Extension, Bytes = received,
                Purpose = attempt.Purpose, TargetId = attempt.TargetId, OwnerId = owner, CreatedUtc = data.Now };
            data.Db.Add(media);
            switch (attempt.Purpose)
            {
                case MediaPurpose.InstructorAvatar: (await data.Find<InstructorProfile>(owner, ct)).AvatarId = media.Id; break;
                case MediaPurpose.StudentAvatar: (await data.Find<StudentProfile>(owner, ct)).AvatarId = media.Id; break;
                case MediaPurpose.LessonMaterial:
                    var last = await data.Read<LessonFile>().Where(l => l.LessonId == media.TargetId).MaxAsync(l => l.Position, ct);
                    data.Db.Add(new LessonFile { LessonId = media.TargetId, MediaId = media.Id, Position = (last ?? 0) + 1 });
                    var lessonInfo = await enrollments.LessonInfo(media.TargetId, ct);
                    (await data.Find<Offering>(lessonInfo.Chapter.OfferingId, ct)).Revision = Guid.NewGuid();
                    break;
            }
            tracking.UpdatedUtc = data.Now; tracking.State = UploadState.Stored; tracking.ReceivedBytes = received; tracking.Code = null;
            // Move once before committing DB references; an ambiguous crash can leave an orphan, not a false success.
            File.Move(temp, storage.FilePath(media.Id)); temp = null;
            return await data.Finish(tx, new FileRow(media.Id, media.Name, media.Bytes, media.Extension), media.Id, ct);
        }
        catch (Exception e) when (e is UseCaseException or IOException or UnauthorizedAccessException or OperationCanceledException or DbUpdateException)
        {
            var state = e switch
            {
                BadHttpRequestException { StatusCode: 413 } => UploadState.Rejected,
                OperationCanceledException => UploadState.Interrupted,
                IOException when errorCode == "transfer-error" => UploadState.Interrupted,
                UseCaseException => UploadState.Rejected,
                _ => UploadState.Incomplete
            };
            if (temp is not null) TryDelete(temp);
            var reason = e is OperationCanceledException ? "interrupted" :
                e is BadHttpRequestException { StatusCode: 413 } ? "received-size" : errorCode;
            await Fail(trackingId, state, reason, received);
            if (e is UseCaseException) throw;
            if (e is BadHttpRequestException { StatusCode: 413 })
                throw new UseCaseException(413, "بدنه از سقف انتقال میزبان بزرگ‌تر است.");
            if (e is OperationCanceledException && ct.IsCancellationRequested) throw;
            throw new UseCaseException(503, "ذخیرهٔ فایل تأیید نشده است؛ وضعیت را با کد پیگیری بررسی کنید.");
        }
    }
    private async Task Fail(Guid id, UploadState state, string reason, long bytes)
    {
        try
        {
            data.Db.ChangeTracker.Clear();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var now = data.Now;
            await data.Db.Set<UploadAttempt>().Where(x => x.Id == id && x.State == UploadState.Receiving)
                .ExecuteUpdateAsync(q => q.SetProperty(x => x.State, state).SetProperty(x => x.Code, reason)
                    .SetProperty(x => x.ReceivedBytes, bytes).SetProperty(x => x.UpdatedUtc, now), timeout.Token);
        }
        catch (Exception) { /* the maintenance job expires an unresolved attempt; no claimed proxy rejection */ }
    }

    public async Task<bool> DiscardStagedAsync(Guid id, CancellationToken ct)
    {
        var isVoice = false;
        await using (var tx = await data.Transaction(ct))
        {
            await access.Load(ct);
            var actor = access.ActorId;
            var log = await data.Db.Set<UploadAttempt>().SingleOrDefaultAsync(x => x.Id == id && x.ActorId == actor &&
                (x.Purpose == MediaPurpose.AssignmentPrompt || x.Purpose == MediaPurpose.Submission ||
                 x.Purpose == MediaPurpose.StudentAssignmentVoice || x.Purpose == MediaPurpose.TeacherAssignmentVoice || x.Purpose == MediaPurpose.DiscussionVoice), ct);
            if (log is null) throw LmsError.Missing();
            if (log.State == UploadState.Discarded) return true;
            var media = await data.Db.Set<Media>().SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == actor && x.Purpose == log.Purpose, ct);
            if (media is null || log.State != UploadState.Stored) throw LmsError.Missing();
            if (await data.Read<AssignmentPromptFile>().AnyAsync(x => x.MediaId == id, ct) ||
                await data.Read<SubmissionFile>().AnyAsync(x => x.MediaId == id, ct) ||
                await data.Read<AssessmentGrade>().AnyAsync(x => x.VoiceId == id, ct) ||
                await data.Read<CourseDiscussionMessage>().AnyAsync(x => x.VoiceId == id, ct))
                throw LmsError.Conflict("فایل ثبت‌شده را نمی‌توان از مسیر حذف فایل موقت جدا کرد.");
            isVoice = LmsVoiceRetention.IsVoice(log.Purpose);
            if (isVoice && !TryDeleteVoice(id)) throw new UseCaseException(503, "پاک‌کردن ویس موقت تأیید نشد؛ دوباره تلاش کنید.");
            data.Db.Remove(media);
            log.State = UploadState.Discarded;
            log.Code = "discarded";
            log.UpdatedUtc = data.Now;
            await data.Finish(tx, true, id, ct);
        }
        if (!isVoice) CleanStaged(id);
        return true;
    }

    public async Task<LmsDownload> DownloadAsync(Guid id, CancellationToken ct)
    {
        await access.Load(ct);
        data.Resource(id);
        var m = await data.Read<Media>().SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw LmsError.Missing();
        var user = access.ActorId;
        switch (m.Purpose)
        {
            case MediaPurpose.StudentAvatar when m.OwnerId == user: await access.AsStudent(LmsPermissions.OwnAvatar, ct); break;
            case MediaPurpose.InstructorAvatar when m.OwnerId == user: await access.AsTeacher(LmsPermissions.OwnAvatar, ct); break;
            case MediaPurpose.CourseSyllabusExcel:
            case MediaPurpose.OfferingRosterExcel:
                throw LmsError.Missing(); // Staged personal identifiers are never served by the download route.
            case MediaPurpose.OfferingTitleImage:
            {
                var offering = await access.Offering(m.TargetId, ct);
                if (offering.Offering.TitleCardImageId != id) throw LmsError.Missing();
                if (access.HasTeacher(LmsPermissions.Teach) && (offering.Offering.LeadId == user ||
                    await access.CoAssignment(m.TargetId, ct) is not null)) break;
                if (!access.HasStudent(LmsPermissions.Learn) ||
                    !LmsAccess.CanReadActivities(offering, await access.OwnEnrollment(m.TargetId, ct), await access.ActiveStudy(ct), data.Now))
                    throw LmsError.Missing();
                break;
            }
            case MediaPurpose.AssignmentPrompt:
            {
                var info = await grading.Find(m.TargetId, ct);
                if (info.Assessment.QuizSpec is not null || !await data.Read<AssignmentPromptFile>()
                    .AnyAsync(x => x.MediaId == id && x.AssessmentId == m.TargetId, ct)) throw LmsError.Missing();
                if (access.HasTeacher(LmsPermissions.Teach) && (info.Offering.Offering.LeadId == user ||
                    await access.CoAssignment(info.Assessment.OfferingId, ct) is not null)) break;
                var now = data.Now;
                if (!access.HasStudent(LmsPermissions.Learn) || !AssignmentPolicies.Readable(now, info.Assessment) ||
                    !LmsAccess.CanReadActivities(info.Offering, await access.OwnEnrollment(info.Assessment.OfferingId, ct),
                        await access.ActiveStudy(ct), now)) throw LmsError.Missing();
                break;
            }
            case MediaPurpose.StudentAssignmentVoice:
            case MediaPurpose.Submission:
            {
                var voice = m.Purpose == MediaPurpose.StudentAssignmentVoice;
                var links = await (from sf in data.Read<SubmissionFile>() join s in data.Read<Submission>() on sf.SubmissionId equals s.Id
                                   join assessment in data.Read<Assessment>() on s.AssessmentId equals assessment.Id
                                   join e in data.Read<Enrollment>() on s.EnrollmentId equals e.Id
                                   join r in data.Read<StudyRecord>() on e.StudyRecordId equals r.Id
                                   where sf.MediaId == id && s.AssessmentId == m.TargetId && r.StudentId == m.OwnerId &&
                                         assessment.OfferingId == e.OfferingId
                                   select new { r.StudentId, e.OfferingId }).ToArrayAsync(ct);
                if (voice)
                {
                    if (links.Length != 1) throw LmsError.Missing();
                    var offering = await access.Offering(links[0].OfferingId, ct);
                    if (data.Now >= offering.Term.EndsUtc) throw LmsError.Missing();
                    if (links[0].StudentId == user && access.HasStudent(LmsPermissions.Learn)) break;
                    await access.AsTeaching(offering, LmsPermissions.Teach, ct);
                    await grading.GradeRead(offering, ct);
                    break;
                }
                if (links.Any(x => x.StudentId == user) && access.HasStudent(LmsPermissions.Learn)) break;
                if (links.Length != 1) throw LmsError.Missing();
                await grading.GradeRead(await access.Offering(links[0].OfferingId, ct), ct);
                break;
            }
            case MediaPurpose.DiscussionVoice:
            {
                var view = await DiscussionView(m.TargetId, ct);
                _ = await discussion.CanReadAndMayPost(m.TargetId, view, ct);
                var lead = await discussion.IsLead(m.TargetId, view, ct);
                if (!await discussion.Visible(m.TargetId, lead).AnyAsync(x => x.VoiceId == id, ct)) throw LmsError.Missing();
                break;
            }
            case MediaPurpose.TeacherAssignmentVoice:
            {
                var (_, i, e) = await grading.FindAttempt(m.TargetId, ct);
                if (i.Assessment.QuizSpec is not null) throw LmsError.Missing();
                var grades = data.Read<AssessmentGrade>().Where(g => g.SubmissionId == m.TargetId && g.VoiceId == id);
                if (access.HasStudent(LmsPermissions.Learn) && await grades.AnyAsync(g => g.Published, ct) &&
                    await data.Read<StudyRecord>().AnyAsync(s => s.Id == e.StudyRecordId && s.StudentId == user, ct)) break;
                if (!await grades.AnyAsync(ct)) throw LmsError.Missing();
                await access.AsTeaching(i.Offering, LmsPermissions.Teach, ct);
                await grading.GradeRead(i.Offering, ct);
                break;
            }
            case MediaPurpose.LessonMaterial:
            case MediaPurpose.TemplateMaterial:
            case MediaPurpose.TemplateCover:
            case MediaPurpose.CurriculumFile:
            case MediaPurpose.CurriculumCover:
            {
                if (access.HasTeacher(LmsPermissions.Template))
                {
                    var owned = data.Read<CourseTemplate>().Where(t => t.Active && t.OwnerId == user);
                    var ownsStaged = (m.Purpose is MediaPurpose.TemplateMaterial or MediaPurpose.TemplateCover) && m.OwnerId == user &&
                                     await owned.AnyAsync(t => t.Id == m.TargetId, ct);
                    var ownsVersion = await (from l in data.Read<TemplateVersionMedia>()
                                             join v in data.Read<TemplateVersion>() on l.TemplateVersionId equals v.Id
                                             join t in owned on v.TemplateId equals t.Id
                                             where l.MediaId == id select l.MediaId).AnyAsync(ct);
                    if (ownsStaged || ownsVersion) break;
                }
                var links = m.Purpose == MediaPurpose.TemplateCover
                    ? await data.Read<Lesson>().Where(l => l.CoverMediaId == id).Select(l => l.Id).ToArrayAsync(ct)
                    : await data.Read<LessonFile>().Where(x => x.MediaId == id).Select(x => x.LessonId).ToArrayAsync(ct);
                var materialLinks = await data.Read<LearningMaterial>().Where(r => !r.Removed && (r.MediaId == id || r.CoverId == id || r.InlineImageId == id))
                    .Select(r => r.LessonId).ToArrayAsync(ct);
                var allowed = false; var now = data.Now;
                foreach (var lid in links.Concat(materialLinks).Distinct())
                {
                    var lesson = await enrollments.LessonInfo(lid, ct);
                    if (access.HasTeacher(LmsPermissions.Teach) && (lesson.Info.Offering.LeadId == user ||
                        !lesson.Chapter.Retired && await access.CoAssignment(lesson.Chapter.OfferingId, ct) is { } co &&
                        (lesson.Chapter.PublishedUtc is not null || co.CanPublish && access.HasTeacher(LmsPermissions.Publish))))
                    { allowed = true; break; }
                    if (!access.HasStudent(LmsPermissions.Learn) || !LmsEnrollments.PublishedLesson(lesson, now)) continue;
                    var own = await access.OwnEnrollment(lesson.Chapter.OfferingId, ct);
                    if (LmsAccess.CanReadActivities(lesson.Info, own, await access.ActiveStudy(ct), now))
                    { allowed = true; break; }
                }
                if (!allowed) throw LmsError.Missing();
                break;
            }
            default: throw LmsError.Missing();
        }
        return new(Open(m), Mime(m.Extension), m.Name, m.CreatedUtc)
        {
            ForceAttachment = m.Purpose is MediaPurpose.AssignmentPrompt or MediaPurpose.Submission
        };
    }
    private static string Mime(string ext) => ext switch
    {
        ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".mp4" => "video/mp4", ".pdf" => "application/pdf",
        ".webm" => "video/webm", ".mp3" => "audio/mpeg", ".wav" => "audio/wav", ".ogg" => "audio/ogg",
        ".gif" => "image/gif", ".webp" => "image/webp",
        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", _ => "application/octet-stream"
    };
    private static (string Name, string Extension) Name(string? input)
    {
        var baseName = (input ?? "").Replace('\\', '/').Split('/').Last().Trim();
        var n = IdentityRules.NormalizeDigits(string.Concat(baseName.Where(c => !char.IsControl(c) &&
            c is not ('\u202A' or '\u202B' or '\u202C' or '\u202D' or '\u202E' or '\u2066' or '\u2067' or '\u2068' or '\u2069'))));
        n = Regex.Replace(n, @"(?:[0-9][\p{Cf}\s._-]*){9}[0-9]", "[شناسه‌پوشیده]", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        var ext = Path.GetExtension(n).ToLowerInvariant();
        if (ext.Length > 10) ext = "";
        if (n.Length == 0) n = "فایل بی‌نام";
        if (n.Length > 180) n = n[..(180 - ext.Length)] + ext;
        return (n, ext);
    }
    internal static bool ValidVoice(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length is <= 44 or > UploadLimits.VoiceBytes || (file.Length & 1) != 0) return false;
            Span<byte> h = stackalloc byte[44];
            file.ReadExactly(h);
            return h[..4].SequenceEqual("RIFF"u8) && BinaryPrimitives.ReadUInt32LittleEndian(h[4..]) == file.Length - 8 &&
                h[8..16].SequenceEqual("WAVEfmt "u8) && BinaryPrimitives.ReadUInt32LittleEndian(h[16..]) == 16 &&
                BinaryPrimitives.ReadUInt16LittleEndian(h[20..]) == 1 && BinaryPrimitives.ReadUInt16LittleEndian(h[22..]) == 1 &&
                BinaryPrimitives.ReadUInt32LittleEndian(h[24..]) == UploadLimits.VoiceSampleRate &&
                BinaryPrimitives.ReadUInt32LittleEndian(h[28..]) == 2 * UploadLimits.VoiceSampleRate &&
                BinaryPrimitives.ReadUInt16LittleEndian(h[32..]) == 2 && BinaryPrimitives.ReadUInt16LittleEndian(h[34..]) == 16 &&
                h[36..40].SequenceEqual("data"u8) && BinaryPrimitives.ReadUInt32LittleEndian(h[40..]) == file.Length - 44;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    // Physical deletion comes before DB unlinking; retry from the durable row after I/O failure.
    internal bool TryDeleteVoice(Guid id)
    {
        try { File.Delete(storage.FilePath(id)); return true; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or UseCaseException) { return false; }
    }

    private static bool ValidSignature(string path, string ext)
    {
        try
        {
            using var file = File.OpenRead(path);
            Span<byte> h = stackalloc byte[16];
            if (file.ReadAtLeast(h, 12, throwOnEndOfStream: false) < 12) return false;
            return ext switch
            {
                ".jpg" or ".jpeg" => h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF,
                ".png" => h.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
                ".pdf" => h.StartsWith("%PDF-"u8),
                ".mp4" => h[4..].StartsWith("ftyp"u8),
                ".webm" => h[0] == 0x1a && h[1] == 0x45 && h[2] == 0xdf && h[3] == 0xa3 && WebmContainer(file),
                ".mp3" => h.StartsWith("ID3"u8) || h[0] == 0xff && (h[1] & 0xe6) == 0xe2 && (h[2] & 0xf0) is > 0 and < 0xf0,
                ".ogg" => h.StartsWith("OggS\0"u8),
                ".wav" => h.StartsWith("RIFF"u8) && h[8..].StartsWith("WAVE"u8),
                ".gif" => h.StartsWith("GIF89a"u8) || h.StartsWith("GIF87a"u8),
                ".webp" => h.StartsWith("RIFF"u8) && h[8..].StartsWith("WEBP"u8),
                ".docx" or ".xlsx" => h[0] == 80 && h[1] == 75 && OfficeStructure(file, ext),
                _ => false
            };
        }
        catch (Exception e) when (e is IOException or InvalidDataException or OverflowException or NotSupportedException) { return false; }
    }
    private static bool WebmContainer(Stream file)
    {
        // EBML DocType (0x42,0x82), single-byte size 4, literal WebM.
        file.Position = 0;
        Span<byte> bytes = stackalloc byte[512];
        var n = file.ReadAtLeast(bytes, bytes.Length, false);
        return bytes[..n].IndexOf(new byte[] { 0x42, 0x82, 0x84, 0x77, 0x65, 0x62, 0x6d }) >= 0;
    }
    private static bool OfficeStructure(Stream file, string ext)
    {
        file.Position = 0;
        using var z = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
        return z.Entries.Count is > 0 and <= 4096 && z.Entries.Sum(x => x.Length) <= 1_000_000_000 &&
            z.GetEntry("[Content_Types].xml") is not null && z.GetEntry(ext == ".docx" ? "word/document.xml" : "xl/workbook.xml") is not null &&
            !z.Entries.Any(x => x.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) ||
                x.FullName.Contains("activeX", StringComparison.OrdinalIgnoreCase) || x.FullName.Contains("../", StringComparison.Ordinal));
    }
    internal void CleanStaged(Guid id) { try { TryDelete(storage.FilePath(id)); } catch (UseCaseException) { } }
    internal void CleanTemp(Guid id) { try { TryDelete(storage.TempPath(id)); } catch (UseCaseException) { } }
    private static void TryDelete(string file) { try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
}
