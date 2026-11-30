namespace USPSimGame.Services.Teams;

public class TeamNotifierService : ITeamNotifierService
{
    private readonly ILogger<TeamNotifierService> _logger;

    public event Func<int, Task>? OnTeamAreaChanged;
    public event Func<int, Task>? OnMonthlyIncomePaid;

    public TeamNotifierService(ILogger<TeamNotifierService> logger)
    {
        _logger = logger;
    }

    public Task NotifyTeamAreaChangedAsync(int gameSessionId) =>
        InvokeHandlersAsync(OnTeamAreaChanged, gameSessionId, "team area change");

    public Task NotifyMonthlyIncomePaidAsync(int gameSessionId) =>
        InvokeHandlersAsync(OnMonthlyIncomePaid, gameSessionId, "monthly income paid");

    private async Task InvokeHandlersAsync(Func<int, Task>? eventHandlers, int gameSessionId, string eventName)
    {
        if (eventHandlers == null) return;

        foreach (var handler in eventHandlers.GetInvocationList())
        {
            try
            {
                if (handler is Func<int, Task> func)
                {
                    await func.Invoke(gameSessionId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "TeamNotifierService: Error invoking {EventName} handler.", eventName);
            }
        }
    }
}
