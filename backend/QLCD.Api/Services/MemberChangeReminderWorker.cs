using MediatR;
using QLCD.Application.Features.MemberChanges;
namespace QLCD.Api.Services;

public sealed class MemberChangeReminderWorker(IServiceScopeFactory scopes, ILogger<MemberChangeReminderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15));
        while (!ct.IsCancellationRequested)
        {
            try {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new RemindOverdueMemberChanges(),ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception error) { logger.LogWarning("Member reminder failed ({Type}); retry next interval",error.GetType().Name); }
            try { if(!await timer.WaitForNextTickAsync(ct)) break; }
            catch (OperationCanceledException) { break; }
        }
    }
}
