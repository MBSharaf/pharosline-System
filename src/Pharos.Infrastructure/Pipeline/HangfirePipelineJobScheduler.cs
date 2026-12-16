using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Pharos.Application.Pipeline;

namespace Pharos.Infrastructure.Pipeline;

public sealed class WorkspacePipelineWorker(IServiceScopeFactory scopeFactory)
{
    public async Task ExecuteAsync(Guid runId, Guid workspaceId)
    {
        using var scope = scopeFactory.CreateScope();
        var orchestrator = scope.ServiceProvider.GetRequiredService<PipelineOrchestratorService>();
        await orchestrator.ExecuteWorkspaceRunAsync(runId, workspaceId);
    }

    public async Task ExecuteScheduledDailyRunAsync()
    {
        using var scope = scopeFactory.CreateScope();
        var orchestrator = scope.ServiceProvider.GetRequiredService<PipelineOrchestratorService>();
        await orchestrator.StartBatchAsync("scheduler:daily", new StartRunBatchRequest(null, null, null), "Scheduled", CancellationToken.None);
    }
}

public sealed class HangfirePipelineJobScheduler(IBackgroundJobClient backgroundJobs) : IPipelineJobScheduler
{
    public void EnqueueWorkspaceRun(Guid runId, Guid workspaceId)
    {
        backgroundJobs.Enqueue<WorkspacePipelineWorker>(w => w.ExecuteAsync(runId, workspaceId));
    }
}
