using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using USPSimGame.Data.Enums;
using USPSimGame.Data.Models;
using USPSimGame.Services;
using USPSimGame.Services.Installations;

namespace USPSimGame.Components.Game.Installations;

// All ground is shared, so this team votes on every installation another team proposes. A card stays until
// the team accepts or declines it, and the next one waits behind it. When another team declines one of this
// team's own proposals, that news comes first.
public partial class BuildRequestPopup : ComponentBase, IDisposable
{
    protected const int MaxCardsShown = 3;

    [Inject] public IInstallationService InstallationService { get; set; } = default!;
    [Inject] public IPlanNotifierService PlanNotifier { get; set; } = default!;
    [Inject] public IJSRuntime JSRuntime { get; set; } = default!;
    [Inject] public ILogger<BuildRequestPopup> Logger { get; set; } = default!;

    [Parameter, EditorRequired] public int GameSessionId { get; set; }
    [Parameter, EditorRequired] public int TeamId { get; set; }
    [Parameter, EditorRequired] public IReadOnlyList<InstallationOption> Options { get; set; } = [];

    // Opens the build bar, so the team can place a declined installation somewhere else.
    [Parameter] public EventCallback OnChooseNewLocation { get; set; }

    // Steps aside while a plan panel uses the same corner of the screen; the cards come back afterwards.
    [Parameter] public bool Hidden { get; set; }

    protected List<BuildRequestModel> Requests { get; private set; } = [];
    protected List<BuildRequestModel> Declines { get; private set; } = [];
    // The card just voted on stays a moment with the result, so the player sees the vote went through.
    protected BuildRequestModel? Voted { get; private set; }
    protected bool VotedAccept { get; private set; }

    protected bool IsDecline => Voted == null && Declines.Count > 0;
    protected BuildRequestModel? Current => Voted ?? (IsDecline ? Declines[0] : Requests.FirstOrDefault());
    protected int CardCount => Declines.Count + Requests.Count;
    protected bool IsVoting { get; private set; }

    // Only declines that happen while this screen is open pop up; older ones were already seen.
    private readonly DateTime _openedAtUtc = DateTime.UtcNow;
    private readonly HashSet<int> _closedDeclines = [];

    protected override async Task OnInitializedAsync()
    {
        PlanNotifier.OnPlansChanged += HandlePlansChangedAsync;
        await LoadAsync();
    }

    protected string NameOf(InstallationType type) => Options.FirstOrDefault(o => o.Type == type)?.Name ?? "Installation";

    protected async Task VoteAsync(bool accept)
    {
        if (Current is not { } request || IsVoting) return;
        IsVoting = true;
        try
        {
            await InstallationService.VoteAsync(request.PlanId, TeamId, accept);
            (Voted, VotedAccept) = (request, accept);
            StateHasChanged();
            await Task.Delay(1500);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "BuildRequestPopup: Error saving the vote on Plan #{PlanId}.", request.PlanId);
        }
        finally
        {
            Voted = null;
            IsVoting = false;
        }
    }

    protected void CloseDecline()
    {
        _closedDeclines.Add(Declines[0].PlanId);
        Declines.RemoveAt(0);
    }

    protected async Task ChooseNewLocationAsync()
    {
        CloseDecline();
        await OnChooseNewLocation.InvokeAsync();
    }

    protected async Task ShowLocationAsync()
    {
        if (Current is { } card)
        {
            await JSRuntime.InvokeVoidAsync("uspsim2d5.showInstallationLocation", card.Longitude, card.Latitude);
        }
    }

    // Another player's change arrives on another thread; update on this component's own.
    private async Task HandlePlansChangedAsync(int gameSessionId)
    {
        if (gameSessionId != GameSessionId) return;

        await InvokeAsync(async () =>
        {
            await LoadAsync();
            StateHasChanged();
        });
    }

    private async Task LoadAsync()
    {
        try
        {
            Requests = await InstallationService.GetOpenBuildRequestsAsync(GameSessionId, TeamId);
            var declines = await InstallationService.GetDeclinedProposalsAsync(GameSessionId, TeamId, _openedAtUtc);
            Declines = declines.Where(d => !_closedDeclines.Contains(d.PlanId)).ToList();
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "BuildRequestPopup: Error loading the build requests.");
        }
    }

    public void Dispose()
    {
        PlanNotifier.OnPlansChanged -= HandlePlansChangedAsync;
    }
}
