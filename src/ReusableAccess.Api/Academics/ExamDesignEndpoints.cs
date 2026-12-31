using Microsoft.AspNetCore.Mvc;
using ReusableAccess.Application.Academics;
using ReusableAccess.Contracts;

namespace ReusableAccess.Api.Academics;

internal static class ExamDesignEndpoints
{
    private static IResult Data<T>(T value) => Results.Ok(new { data=value });
    internal static void MapExamDesign(this RouteGroupBuilder lms)
    {
        var api=lms.MapGroup("/exam-design");
        api.AddEndpointFilter(async (c,next)=>{c.HttpContext.Response.Headers.CacheControl="private, no-store";return await next(c);});
        api.MapGet("/archive",async (int? page,string? search,IExamDesign s,CancellationToken ct)=>Data(await s.Archive(page??1,search,ct))).WithName("lms.examdesign.archive");
        var o=api.MapGroup("/offering/{offering:guid}");
        o.MapGet("",async (Guid offering,IExamDesign s,CancellationToken ct)=>Data(await s.Home(offering,ct))).WithName("lms.examdesign.home");
        o.MapGet("/context",async (Guid offering,IExamDesign s,CancellationToken ct)=>Data(await s.Context(offering,ct))).WithName("lms.examdesign.context");
        o.MapGet("/exams",async (Guid offering,int? page,IExamDesign s,CancellationToken ct)=>Data(await s.OfferingExams(offering,page??1,ct))).WithName("lms.examdesign.offeringexams");
        o.MapGet("/bank",async (Guid offering,string? term,int? difficulty,bool? scenario,string? topic,Guid? origin,int? page,string? tab,IExamDesign s,CancellationToken ct)=>Data(await s.Bank(offering,term,difficulty,scenario,topic,origin,page??1,ct,tab))).WithName("lms.examdesign.bank");
        o.MapGet("/bank/{item:guid}",async (Guid offering,Guid item,IExamDesign s,CancellationToken ct)=>Data(await s.BankItem(offering,item,ct))).WithName("lms.examdesign.bankitem");
        o.MapGet("/bank/{item:guid}/pick",async (Guid offering,Guid item,IExamDesign s,CancellationToken ct)=>Data(await s.BankPick(offering,item,ct))).WithName("lms.examdesign.bankpick");
        o.MapPost("/quick",async (Guid offering,ExamDesignQuickInput input,IExamDesign s,CancellationToken ct)=>Data(await s.Quick(offering,input,ct))).WithMetadata(new RequestSizeLimitAttribute(16_384),new LmsReadOnlyPost()).WithName("lms.examdesign.quick");
        o.MapPost("/word",async (Guid offering,ExamDesignUpload input,IExamDesign s,CancellationToken ct)=>Data(await s.InspectWord(offering,input,ct))).WithMetadata(new RequestSizeLimitAttribute(3*1024*1024),new LmsReadOnlyPost()).RequireRateLimiting("lms-sensitive").WithName("lms.examdesign.wordpreview");
        o.MapPost("/ai/source",async (Guid offering,ExamDesignUpload input,IExamDesign s,CancellationToken ct)=>Data(await s.ExtractSource(offering,input,ct))).WithMetadata(new RequestSizeLimitAttribute(3*1024*1024),new LmsReadOnlyPost()).RequireRateLimiting("lms-sensitive").WithName("lms.examdesign.aisource");
        o.MapPost("/ai/suggest",async (Guid offering,ExamDesignAiInput input,IExamDesign s,CancellationToken ct)=>Data(await s.Suggest(offering,input,ct))).WithMetadata(new RequestSizeLimitAttribute(131_072)).RequireRateLimiting("lms-ai").WithName("lms.examdesign.aisuggest");
        o.MapPost("/save",async (Guid offering,ExamDesignForm input,IExamDesign s,CancellationToken ct)=>Data(await s.Save(offering,input,ct))).WithMetadata(new RequestSizeLimitAttribute(6*1024*1024)).WithName("lms.examdesign.save");
        o.MapGet("/exam/{exam:guid}",async (Guid offering,Guid exam,IExamDesign s,CancellationToken ct)=>Data(await s.Get(offering,exam,ct))).WithName("lms.examdesign.detail");
        o.MapPost("/exam/{exam:guid}/questions/{question:guid}/revise",async (Guid offering,Guid exam,Guid question,ExamDesignReviseQuestion input,IExamDesign s,CancellationToken ct)=>Data(await s.ReviseQuestion(offering,exam,question,input,ct))).WithMetadata(new RequestSizeLimitAttribute(262_144)).WithName("lms.examdesign.revisequestion");
        o.MapGet("/copy/{source:guid}",async (Guid offering,Guid source,IExamDesign s,CancellationToken ct)=>Data(await s.Copy(offering,source,ct))).WithName("lms.examdesign.copy");
        o.MapGet("/print/{exam:guid}",async (Guid offering,Guid exam,IExamDesign s,CancellationToken ct)=>Data(await s.Print(offering,exam,ct))).WithName("lms.examdesign.print");
        o.MapPost("/exam/{exam:guid}/action",async (Guid offering,Guid exam,ExamDesignDecision input,IExamDesign s,CancellationToken ct)=>Data(await s.Act(offering,exam,input,ct))).WithMetadata(new RequestSizeLimitAttribute(4096)).WithName("lms.examdesign.teacheract");
        o.MapGet("/student",async (Guid offering,IExamDesign s,CancellationToken ct)=>Data(await s.StudentHome(offering,ct))).WithName("lms.examdesign.student");
        o.MapGet("/student/{exam:guid}",async (Guid offering,Guid exam,IExamDesign s,CancellationToken ct)=>Data(await s.Attempt(offering,exam,false,null,ct))).WithName("lms.examdesign.attempt");
        o.MapPost("/student/{exam:guid}/start",async (Guid offering,Guid exam,IExamDesign s,CancellationToken ct)=>Data(await s.Attempt(offering,exam,true,null,ct))).WithName("lms.examdesign.start");
        o.MapPost("/student/{exam:guid}/answer",async (Guid offering,Guid exam,ExamDesignAttemptChange input,IExamDesign s,CancellationToken ct)=>Data(await s.Attempt(offering,exam,false,input,ct))).WithMetadata(new RequestSizeLimitAttribute(4096)).WithName("lms.examdesign.answer");
        o.MapGet("/student/{exam:guid}/result",async (Guid offering,Guid exam,IExamDesign s,CancellationToken ct)=>Data(await s.Result(offering,exam,ct))).WithName("lms.examdesign.result");
        o.MapPost("/student/{exam:guid}/appeal",async (Guid offering,Guid exam,ExamDesignAppealInput input,IExamDesign s,CancellationToken ct)=>Data(await s.Appeal(offering,exam,input,ct))).WithMetadata(new RequestSizeLimitAttribute(16384)).WithName("lms.examdesign.appeal");
        o.MapGet("/exam/{exam:guid}/analytics",async (Guid offering,Guid exam,IExamDesign s,CancellationToken ct)=>Data(await s.AnalyzeResults(offering,exam,ct)))
            .WithName("lms.examdesign.analytics").RequireRateLimiting("lms-sensitive");
        o.MapGet("/exam/{exam:guid}/results",async (Guid offering,Guid exam,IExamDesign s,CancellationToken ct)=>Data(await s.ReleaseStatus(offering,exam,ct))).WithName("lms.examdesign.releasestatus");
        o.MapPost("/exam/{exam:guid}/results/mode",async (Guid offering,Guid exam,ExamDesignResultModeInput input,IExamDesign s,CancellationToken ct)=>Data(await s.SetResultMode(offering,exam,input,ct)))
            .WithMetadata(new RequestSizeLimitAttribute(4096)).WithName("lms.examdesign.resultmode");
        o.MapPost("/exam/{exam:guid}/results/publish",async (Guid offering,Guid exam,IExamDesign s,CancellationToken ct)=>Data(await s.PublishResults(offering,exam,ct))).WithMetadata(new RequestSizeLimitAttribute(4096)).WithName("lms.examdesign.releaseresults");
        o.MapPost("/exam/{exam:guid}/results/appeals/{student:guid}",async (Guid offering,Guid exam,Guid student,ExamDesignAppealInput input,IExamDesign s,CancellationToken ct)=>Data(await s.ReplyToAppeal(offering,exam,student,input,ct))).WithMetadata(new RequestSizeLimitAttribute(16384)).WithName("lms.examdesign.replyappeal");
        var staff=api.MapGroup("/staff");
        staff.MapGet("",async(IExamDesign s,CancellationToken ct)=>Data(await s.StaffHome(ct))).WithName("lms.examdesign.staff");
        staff.MapGet("/{exam:guid}/case",async(Guid exam,ExamDesignRole role,IExamDesign s,CancellationToken ct)=>Data(await s.Case(exam,role,ct))).WithName("lms.examdesign.case");
        staff.MapGet("/{exam:guid}/questions",async(Guid exam,IExamDesign s,CancellationToken ct)=>Data(await s.CenterQuestions(exam,ct))).WithName("lms.examdesign.centerquestions");
        staff.MapGet("/{exam:guid}/key",async(Guid exam,ExamDesignRole role,IExamDesign s,CancellationToken ct)=>Data(await s.Keys(exam,role,ct))).WithName("lms.examdesign.keys");
        staff.MapGet("/{exam:guid}/roster",async(Guid exam,ExamDesignRole role,IExamDesign s,CancellationToken ct)=>Data(await s.Roster(exam,role,ct))).WithName("lms.examdesign.roster");
        staff.MapPost("/{exam:guid}/roster",async(Guid exam,ExamDesignRosterSwap input,IExamDesign s,CancellationToken ct)=>Data(await s.AttachRoster(exam,input,ct))).WithMetadata(new RequestSizeLimitAttribute(3*1024*1024)).RequireRateLimiting("lms-sensitive").WithName("lms.examdesign.attachroster");
        staff.MapPost("/{exam:guid}/action",async(Guid exam,ExamDesignRole role,ExamDesignStaffAction input,IExamDesign s,CancellationToken ct)=>Data(await s.StaffAct(exam,role,input,ct))).WithMetadata(new RequestSizeLimitAttribute(16_384)).WithName("lms.examdesign.staffact");
        staff.MapGet("/{exam:guid}/questions.docx",async(Guid exam,IExamDesign s,CancellationToken ct)=>Results.File(await s.CenterWord(exam,ct),"application/vnd.openxmlformats-officedocument.wordprocessingml.document","exam-"+exam.ToString("N")+".docx")).WithName("lms.examdesign.export");
        var admin=api.MapGroup("/grants").RequireAuthorization("PlatformAdmin");
        admin.MapGet("/{faculty:guid}",async(Guid faculty,IExamDesign s,CancellationToken ct)=>Data(await s.Grants(faculty,ct))).WithName("lms.examdesign.grants");
        admin.MapPost("",async(ExamDesignAccessGrant input,IExamDesign s,CancellationToken ct)=>Data(await s.Grant(input,ct))).WithMetadata(new RequestSizeLimitAttribute(4096)).WithName("lms.examdesign.grant");
    }
}
