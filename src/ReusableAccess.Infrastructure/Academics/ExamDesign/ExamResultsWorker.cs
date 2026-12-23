using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReusableAccess.Contracts;
using ReusableAccess.Domain.Academics;

namespace ReusableAccess.Infrastructure.Academics;

internal sealed class ExamResultsWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<ExamResultsWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        try
        {
            do
            {
                if (!config.GetValue<bool>("ExamDesign:Enabled")) continue;
                try { await PublishDue(ct); }
                catch (Exception) when (!ct.IsCancellationRequested)
                { log.LogWarning("Exam result publication poll failed; check the exam schema and database availability."); }
            } while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }

    private async Task PublishDue(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var data = scope.ServiceProvider.GetRequiredService<LmsData>();
        var now = data.Now;
        var ids = await data.Read<ExamDesignDraft>().Where(x => x.AutoPublishResults && x.ResultsPublishedUtc == null &&
            x.ResultsCloseUtc <= now && x.Mode == (int)ExamDesignMode.Electronic && x.State == (int)ExamDesignState.Published)
            .OrderBy(x => x.ResultsCloseUtc).ThenBy(x => x.Id).Select(x => x.Id).ToArrayAsync(ct);
        foreach (var id in ids)
        {
            ct.ThrowIfCancellationRequested();
            await using var job = scopes.CreateAsyncScope();
            try { await job.ServiceProvider.GetRequiredService<LmsExamDesign>().AutoRelease(id, ct); }
            catch (Exception) when (!ct.IsCancellationRequested)
            { log.LogWarning("Automatic publication for exam {ExamId} failed and will retry.", id); }
        }
    }
}
