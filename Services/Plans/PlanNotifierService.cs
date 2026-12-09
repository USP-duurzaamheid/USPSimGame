namespace USPSimGame.Services;

public class PlanNotifierService : IPlanNotifierService
{
    private readonly ILogger<PlanNotifierService> _logger;

    public event Func<int, Task>? OnPlansChanged;
    public event Func<int, int, Task>? OnPlanLockChanged;

    public PlanNotifierService(ILogger<PlanNotifierService> logger)
    {
        _logger = logger;
    }

    // The handlers update the players' screens and are not awaited: a screen that doesn't answer
    // (a closed or reloaded tab, a laptop asleep) would otherwise hold up the caller, such as a vote or the game loop.
    public Task NotifyPlansChangedAsync(int gameSessionId)
    {
        if (OnPlansChanged != null)
        {
            foreach (var handler in OnPlansChanged.GetInvocationList())
            {
                if (handler is Func<int, Task> func)
                {
                    _ = RunPlansChangedHandlerAsync(func, gameSessionId);
                }
            }
        }
        return Task.CompletedTask;
    }

    private async Task RunPlansChangedHandlerAsync(Func<int, Task> handler, int gameSessionId)
    {
        try
        {
            await handler(gameSessionId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "PlanNotifierService: Error invoking plans changed handler.");
        }
    }

    public async Task NotifyPlanLockChangedAsync(int planId, int gameSessionId)
    {
        if (OnPlanLockChanged != null)
        {
            var handlers = OnPlanLockChanged.GetInvocationList();
            foreach (var handler in handlers)
            {
                try
                {
                    if (handler is Func<int, int, Task> func)
                    {
                        await func.Invoke(planId, gameSessionId);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "PlanNotifierService: Error invoking plan lock changed handler.");
                }
            }
        }
    }
}
