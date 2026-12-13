using Microsoft.AspNetCore.Components;
using USPSimGame.Data.Entities;
using USPSimGame.Services;
using USPSimGame.Services.Auth;
using USPSimGame.Services.PlayerSessions;
using USPSimGame.Services.GameSessions;
using USPSimGame.Services.Teams;
using USPSimGame.Services.Plans;
using USPSimGame.Services.Costing;

namespace USPSimGame.Components.Game.ControlBarFiles;

public partial class StatTeamInfo : ComponentBase, IDisposable
{
    [Inject] public ITeamService TeamService { get; set; } = default!;
    [Inject] public ITeamBudgetService TeamBudgetService { get; set; } = default!;
    [Inject] public IGameSessionNotifierService SessionNotifier { get; set; } = default!;
    [Inject] public IPlanNotifierService PlanNotifier { get; set; } = default!;

    [Parameter, EditorRequired] public int TeamId { get; set; }

    protected double CurrentBalance { get; set; } = 100;
    protected double MonthlyExpenseBurden { get; set; } = 0;
    protected double MonthlyIncome { get; set; } = 0;

    protected string CreditsTooltip
    {
        get
        {
            var tooltip = $"Campus Credits (CC) are your organization's budget: you use them to pay for installations. Available: {CurrentBalance:N0} CC";
            if (MonthlyIncome > 0)
            {
                tooltip += $" · income +{MonthlyIncome:N0} CC per month";
            }
            if (MonthlyExpenseBurden > 0)
            {
                tooltip += $" · running costs -{MonthlyExpenseBurden:N1} CC per month";
            }
            return CurrentBalance < 0 ? $"{tooltip} · note: your balance is negative!" : tooltip;
        }
    }

    private int _loadedTeamId = -1;

    protected override void OnInitialized()
    {
        SessionNotifier.OnGameSessionStateChanged += HandleSessionStateChangedAsync;
        PlanNotifier.OnPlansChanged += HandlePlansChangedAsync;
    }

    protected override async Task OnParametersSetAsync()
    {
        // Note: this component's parent (ControlBar) re-renders every second to drive a
        // countdown timer, which would otherwise re-trigger a DB reload here every second too.
        // Only reload when the TeamId parameter actually changes; ongoing balance updates are
        // driven exclusively by the notifier events below, which fire once per real change
        // after all DB writes for that tick are committed. Reloading on every render created a
        // race where an old, slow-to-complete per-second read could overwrite a newer, correct
        // notifier-triggered read (e.g. right after the starting budget is paid).
        if (TeamId != _loadedTeamId)
        {
            _loadedTeamId = TeamId;
            await LoadBudgetStatusAsync();
        }
    }

    private async Task HandleSessionStateChangedAsync(GameSession session)
    {
        await InvokeAsync(RefreshAsync);
    }

    private async Task HandlePlansChangedAsync(int gameSessionId)
    {
        await InvokeAsync(RefreshAsync);
    }

    public async Task RefreshAsync()
    {
        await LoadBudgetStatusAsync();
        StateHasChanged();
    }

    private async Task LoadBudgetStatusAsync()
    {
        if (TeamId <= 0) return;
        try
        {
            var team = await TeamService.GetTeamByIdAsync(TeamId);
            if (team != null)
            {
                CurrentBalance = team.InvestmentPointsBalance;
                MonthlyIncome = team.MonthlyIncome;
            }
            MonthlyExpenseBurden = await TeamBudgetService.GetTeamMonthlyExpenseBurdenAsync(TeamId);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[StatTeamInfo] Error loading budget status: {ex.Message}");
        }
    }

    public void Dispose()
    {
        SessionNotifier.OnGameSessionStateChanged -= HandleSessionStateChangedAsync;
        PlanNotifier.OnPlansChanged -= HandlePlansChangedAsync;
    }
}
