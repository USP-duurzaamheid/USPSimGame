using Microsoft.AspNetCore.Components;
using USPSimGame.Data.Entities;
using USPSimGame.Services;
using USPSimGame.Services.Plans;

namespace USPSimGame.Components.Game.Installations;

// A placed installation only needs to show how the other teams voted, not the full development plan panel.
public partial class InstallationVotesPanel : ComponentBase, IDisposable
{
    [Inject] public IPlanService PlanService { get; set; } = default!;
    [Inject] public IPlanNotifierService PlanNotifier { get; set; } = default!;

    [Parameter, EditorRequired] public Plan Plan { get; set; } = default!;
    [Parameter, EditorRequired] public IReadOnlyList<Team> Teams { get; set; } = [];
    [Parameter] public EventCallback OnClose { get; set; }

    protected IEnumerable<Team> OtherTeams => Teams.Where(t => t.Id != Plan.TeamId);

    private List<PlanTeamJudgment> _judgments = [];
    private int _loadedPlanId;

    protected override void OnInitialized() => PlanNotifier.OnPlansChanged += HandlePlansChangedAsync;

    // Only when another installation is opened; new votes come in through HandlePlansChangedAsync.
    protected override async Task OnParametersSetAsync()
    {
        if (Plan.Id == _loadedPlanId) return;
        _loadedPlanId = Plan.Id;
        _judgments = await PlanService.GetPlanJudgmentsAsync(Plan.Id);
    }

    protected string VoteOf(Team team) => _judgments.FirstOrDefault(j => j.TeamId == team.Id)?.Judgment switch
    {
        PlanJudgmentType.Approve or PlanJudgmentType.Join => "Accepted",
        PlanJudgmentType.Reject => "Declined",
        _ => "Undecided"
    };

    // A vote from another team shows up straight away.
    private async Task HandlePlansChangedAsync(int gameSessionId)
    {
        if (gameSessionId != Plan.GameSessionId) return;

        await InvokeAsync(async () =>
        {
            _judgments = await PlanService.GetPlanJudgmentsAsync(Plan.Id);
            StateHasChanged();
        });
    }

    public void Dispose() => PlanNotifier.OnPlansChanged -= HandlePlansChangedAsync;
}
