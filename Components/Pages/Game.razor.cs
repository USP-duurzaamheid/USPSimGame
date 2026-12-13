using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using OpenLayers.Blazor;
using USPSimGame.Components.Game;
using USPSimGame.Components.Game.BurgerMenu;
using USPSimGame.Components.Game.Map;
using USPSimGame.Components.Game.Plans;
using USPSimGame.Data.Entities;
using USPSimGame.Data.Enums;
using USPSimGame.Data.Models;
using USPSimGame.Data.Preview;
using USPSimGame.Services;
using USPSimGame.Services.Auth;
using USPSimGame.Services.PlayerSessions;
using USPSimGame.Services.GameSessions;
using USPSimGame.Services.Installations;
using USPSimGame.Services.Teams;
using USPSimGame.Services.Plans;
using USPSimGame.Services.Layers;

namespace USPSimGame.Components.Pages;

public partial class Game : ComponentBase, IDisposable
{
    [Inject]
    public PlayerSessionState PlayerSessionState { get; set; } = default!;

    [Inject]
    public IMapLayerService MapLayerService { get; set; } = default!;

    [Inject]
    public IPlanService PlanService { get; set; } = default!;

    [Inject]
    public ITeamService TeamService { get; set; } = default!;

    [Inject]
    public ITeamNotifierService TeamNotifier { get; set; } = default!;

    [Inject]
    public IGameSessionService GameSessionService { get; set; } = default!;

    [Inject]
    public IGameSessionNotifierService Notifier { get; set; } = default!;

    [Inject]
    public IInstallationService InstallationService { get; set; } = default!;

    [Inject]
    public IPlanNotifierService PlanNotifier { get; set; } = default!;

    [Inject]
    public IJSRuntime JSRuntime { get; set; } = default!;

    [Inject]
    public NavigationManager Navigation { get; set; } = default!;

    [Inject]
    public ILogger<Game> Logger { get; set; } = default!;

    protected InsightBurgerMenu? insightBurgerMenu;
    protected PlansControlPanel? plansControlPanel;
    protected MapFeaturePropertiesPanel? propertiesPanel;
    private DotNetObjectReference<Game>? _dotNetRef;
    private readonly CancellationTokenSource _previewEventsCts = new();
    private bool _previewEventsScheduled;

    protected bool ShowPlanAddEditPanel { get; set; } = false;
    protected Plan? PlanToEdit { get; set; }
    protected Plan? ActivePlan { get; set; }
    protected string? LockErrorMessage { get; set; }
    protected List<Team> SessionTeams { get; set; } = new();

    protected List<DilemmaModel> Dilemmas { get; set; } = new();
    protected DilemmaModel? IncomingDilemma { get; set; }
    protected string? NewDilemmaCode { get; set; }
    protected List<DilemmaModel> CompletedDilemmas { get; set; } = new();
    protected List<DilemmaModel> MissedDilemmas { get; set; } = new();
    protected int SustainabilityPoints { get; set; } = GamePreviewData.PreviewControlBarConstants.SustainabilityPoints;
    protected List<FineModel> Fines { get; set; } = new();
    protected double? LatestIncomeAmount { get; set; }
    protected IReadOnlyList<InstallationOption> InstallationOptions => GamePreviewData.PreviewInstallationOptions;
    protected bool ActivePlanIsInstallation => ActivePlan != null && USPSimGame.Services.Installations.InstallationService.IsInstallationPlan(ActivePlan);

    protected bool isMapPanelCollapsed { get; set; } = true;

    protected void HandleMapPanelToggle(bool newCollapsed)
    {
        isMapPanelCollapsed = newCollapsed;
    }

    protected void CloseMenuPanelWhenCollapsed(bool isCollapsed)
    {
        if (isCollapsed)
        {
            insightBurgerMenu?.CloseSlot();
        }
    }

    protected void ReceiveDilemma(DilemmaModel dilemma)
    {
        Dilemmas.RemoveAll(d => d.Code == dilemma.Code);
        Dilemmas.Insert(0, dilemma);
        NewDilemmaCode = dilemma.Code;
        IncomingDilemma = dilemma;
    }

    protected void CloseIncomingDilemma()
    {
        IncomingDilemma = null;
    }

    protected void ViewIncomingDilemma()
    {
        IncomingDilemma = null;
        insightBurgerMenu?.OpenDilemmas();
    }

    protected void CompleteDilemma(string dilemmaCode)
    {
        var dilemma = Dilemmas.FirstOrDefault(d => d.Code == dilemmaCode);

        // A dilemma can only be completed once.
        if (dilemma == null || dilemma.Status == DilemmaStatus.Completed)
        {
            return;
        }

        dilemma.Status = DilemmaStatus.Completed;
        SustainabilityPoints += dilemma.RewardPoints;
        CompletedDilemmas.Add(dilemma);
    }

    protected void CloseCompletedDilemma()
    {
        if (CompletedDilemmas.Count > 0)
        {
            CompletedDilemmas.RemoveAt(0);
        }
    }

    protected void ViewCompletedDilemma()
    {
        CompletedDilemmas.Clear();
        insightBurgerMenu?.OpenDilemmas();
    }

    protected void MarkMissedDilemmas()
    {
        // Dilemmas are only shown to players, not to the game admin.
        if (PlayerSessionState.IsAdmin)
        {
            return;
        }

        int currentMonth = PlayerSessionState.CurrentGameSession?.CurrentMonth ?? 0;

        // A missed dilemma stays in the list until it is completed after all.
        foreach (var dilemma in Dilemmas.Where(d => d.Status == DilemmaStatus.Active && d.IsMissed(currentMonth)))
        {
            dilemma.Status = DilemmaStatus.Missed;
            MissedDilemmas.Add(dilemma);
        }
    }

    protected void CloseMissedDilemma()
    {
        if (MissedDilemmas.Count > 0)
        {
            MissedDilemmas.RemoveAt(0);
        }
    }

    protected void ViewMissedDilemma()
    {
        MissedDilemmas.Clear();
        insightBurgerMenu?.OpenDilemmas();
    }

    // After another team declined a placement, the build bar lets the team pick a new spot.
    protected void OpenBuildMenu()
    {
        insightBurgerMenu?.OpenBuildings();
    }

    protected void ReceiveFine(FineModel fine)
    {
        Fines.Insert(0, fine);
    }

    protected void StopFine(string dilemmaCode)
    {
        var fine = Fines.FirstOrDefault(f => f.DilemmaCode == dilemmaCode && f.IsActive);
        if (fine != null)
        {
            fine.EndedMonth = PlayerSessionState.CurrentGameSession?.CurrentMonth ?? 0;
        }
    }

    private const int IncomeToastVisibleMs = 6000;
    private int _incomeToastVersion;

    private async Task HandleMonthlyIncomePaidAsync(int sessionId)
    {
        var teamId = PlayerSessionState.CurrentTeam?.Id;
        if (PlayerSessionState.CurrentGameSession?.Id != sessionId || teamId is not int id) return;

        var team = await TeamService.GetTeamByIdAsync(id);
        if (team == null || team.MonthlyIncome <= 0) return;

        int version = ++_incomeToastVersion;
        LatestIncomeAmount = team.MonthlyIncome;
        await InvokeAsync(StateHasChanged);

        // Fire-and-forget: the notifier awaits handlers one by one, so delaying here would stall the game loop.
        _ = HideIncomeToastLaterAsync(version);
    }

    private async Task HideIncomeToastLaterAsync(int version)
    {
        try
        {
            await Task.Delay(IncomeToastVisibleMs, _previewEventsCts.Token);
        }
        catch (OperationCanceledException)
        {
            return; // page disposed
        }

        // Only hide if no newer income toast replaced this one in the meantime.
        if (version == _incomeToastVersion)
        {
            LatestIncomeAmount = null;
            await InvokeAsync(StateHasChanged);
        }
    }

    protected void CloseIncomeToast()
    {
        LatestIncomeAmount = null;
    }

    private void SchedulePreviewEvents()
    {
        var session = PlayerSessionState.CurrentGameSession;
        if (_previewEventsScheduled || session == null || PlayerSessionState.IsAdmin || session.State == GameState.Setup)
        {
            return;
        }

        _previewEventsScheduled = true;
        _ = RunPreviewEventsAsync();
    }

    private async Task RunPreviewEventsAsync()
    {
        try
        {
            int CurrentMonth() => PlayerSessionState.CurrentGameSession?.CurrentMonth ?? 0;

            await Task.Delay(TimeSpan.FromSeconds(4), _previewEventsCts.Token);
            await InvokeAsync(() =>
            {
                ReceiveDilemma(GamePreviewData.PreviewIncomingDilemma(CurrentMonth()));
                StateHasChanged();
            });

            await Task.Delay(TimeSpan.FromSeconds(8), _previewEventsCts.Token);
            await InvokeAsync(() =>
            {
                ReceiveFine(GamePreviewData.PreviewIncomingFine(CurrentMonth()));
                StateHasChanged();
            });

            await Task.Delay(TimeSpan.FromSeconds(20), _previewEventsCts.Token);
            await InvokeAsync(() =>
            {
                StopFine(GamePreviewData.PreviewStoppingFineDilemmaCode);
                StateHasChanged();
            });

            await Task.Delay(TimeSpan.FromSeconds(10), _previewEventsCts.Token);
            await InvokeAsync(() =>
            {
                CompleteDilemma(GamePreviewData.PreviewCompletingDilemmaCode);
                StateHasChanged();
            });
        }
        catch (TaskCanceledException)
        {
            // The game screen was closed before the example events finished.
        }
    }

    protected Coordinate InitialCenter { get; private set; } = new Coordinate(5.17516, 52.08640);
    protected double InitialZoom { get; private set; } = 15;

    protected override void OnInitialized()
    {
        var session = PlayerSessionState.CurrentGameSession;
        if (session != null && USPSimGame.Utils.GeoCoordinateConverter.TryParseLatLong(session.CenterLatLong, out double lat, out double lon))
        {
            InitialCenter = new Coordinate(lon, lat);
        }
        else
        {
            Logger.LogWarning("Game.razor: Could not resolve CenterLatLong ('{Center}') for session {SessionId} at OnInitialized. Falling back to Utrecht Science Park default.", session?.CenterLatLong, session?.Id);
        }

        InitialZoom = session?.Zoom ?? 15;
        Dilemmas = GamePreviewData.PreviewGetCurrentDilemmas(session?.CurrentMonth ?? 0);
        Fines = GamePreviewData.PreviewGetCurrentFines(session?.CurrentMonth ?? 0);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            Logger.LogInformation("Game.razor: OnAfterRenderAsync (firstRender=true)");

            if (!PlayerSessionState.IsConnected)
            {
                Logger.LogWarning("Game.razor: PlayerSessionState not connected, navigating to home.");
                Navigation.NavigateTo("/");
                return;
            }

            var session = PlayerSessionState.CurrentGameSession;
            Logger.LogInformation("Game.razor: CurrentGameSession Name='{Name}', CenterLatLong='{Center}'", session?.Name, session?.CenterLatLong);

            if (session != null)
            {
                SchedulePreviewEvents();

                try
                {
                    Logger.LogInformation("Game.razor: Loading session map layers for Session #{Id}...", session.Id);
                    var layers = await MapLayerService.GetSessionLayersAsync(session.Id);

                    // Fallback: If any active layer has unpopulated cache for session, trigger pre-fetch on demand
                    if ((!layers.Any() || layers.Any(l => l.IsEnabled && string.IsNullOrEmpty(l.CachedDataContent))) && !string.IsNullOrWhiteSpace(session.CenterLatLong))
                    {
                        Logger.LogInformation("Game.razor: Unpopulated layer cache detected for Session {Id}. Triggering pre-fetch on demand...", session.Id);
                        await MapLayerService.PreFetchAndSaveSessionLayersAsync(session.Id, session.CenterLatLong);
                        layers = await MapLayerService.GetSessionLayersAsync(session.Id);
                    }

                    // Trigger browser HTTP stream download for each active session layer
                    foreach (var layer in layers)
                    {
                        if (layer.IsEnabled && !string.IsNullOrEmpty(layer.CachedDataContent))
                        {
                            Logger.LogInformation("Game.razor: Triggering browser HTTP layer stream for '{Key}' in Session #{Id}...", layer.LayerDefinition.Key, session.Id);
                            await JSRuntime.InvokeVoidAsync("uspsim2d5.loadSessionLayer", session.Id, layer.LayerDefinition.Key);
                        }
                    }
                    SessionTeams = await TeamService.GetTeamsByGameSessionAsync(session.Id);
                    TeamNotifier.OnTeamAreaChanged += HandleTeamAreaChangedAsync;
                    TeamNotifier.OnMonthlyIncomePaid += HandleMonthlyIncomePaidAsync;
                    Notifier.OnGameSessionStateChanged += HandleGameSessionStateChangedAsync;
                    PlanNotifier.OnPlansChanged += HandlePlansChangedAsync;
                    await JSRuntime.InvokeVoidAsync("uspsim2d5.refreshTeamAreas", session.Id);
                    // Example data until the backend decides which build cells lie in a shared zone.
                    await JSRuntime.InvokeVoidAsync("uspsim2d5.renderSharedZones", GamePreviewData.PreviewSharedZones(InitialCenter.Longitude, InitialCenter.Latitude));
                    await SyncInstallationsMonthAsync(session.CurrentMonth);
                    await RefreshInstallationsAsync(session.Id);

                    _dotNetRef = DotNetObjectReference.Create(this);
                    await JSRuntime.InvokeVoidAsync("uspsim2d5.enableMapFeatureInspection", _dotNetRef);
                }
                catch (Exception ex)
                {
                    Logger.LogError(ex, "Game.razor: Error triggering session layer HTTP streams.");
                }
            }
        }
    }

    [JSInvokable]
    public void OnMapFeaturesInspected(List<Data.Models.InspectedFeatureModel> clickedFeatures, double x, double y)
    {
        if (clickedFeatures != null && clickedFeatures.Any() && propertiesPanel != null)
        {
            propertiesPanel.Open(clickedFeatures, x, y);
            InvokeAsync(StateHasChanged);
        }
    }

    private async Task HandleTeamAreaChangedAsync(int sessionId)
    {
        if (PlayerSessionState.CurrentGameSession?.Id == sessionId)
        {
            // Not awaited: the game loop waits for this handler (it fires for every finished installation),
            // and a screen that doesn't answer would hold up the month change of every game.
            _ = RefreshTeamAreasAsync(sessionId);
            await InvokeAsync(StateHasChanged);
        }
    }

    private async Task RefreshTeamAreasAsync(int sessionId)
    {
        try
        {
            await JSRuntime.InvokeVoidAsync("uspsim2d5.refreshTeamAreas", sessionId);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Game.razor: Error refreshing the team areas on the map.");
        }
    }

    private async Task HandleGameSessionStateChangedAsync(GameSession updatedSession)
    {
        if (PlayerSessionState.CurrentGameSession?.Id == updatedSession.Id)
        {
            PlayerSessionState.CurrentGameSession.State = updatedSession.State;
            PlayerSessionState.CurrentGameSession.CurrentMonth = updatedSession.CurrentMonth;
            PlayerSessionState.CurrentGameSession.MonthDurationSeconds = updatedSession.MonthDurationSeconds;
            PlayerSessionState.CurrentGameSession.TargetMonthEndUtc = updatedSession.TargetMonthEndUtc;
            PlayerSessionState.CurrentGameSession.RemainingSecondsOnPause = updatedSession.RemainingSecondsOnPause;
            SchedulePreviewEvents();
            await InvokeAsync(() =>
            {
                MarkMissedDilemmas();
                StateHasChanged();
            });
            // Not awaited: the game loop waits for this handler, and a screen that doesn't answer would hold it up.
            _ = SyncInstallationsMonthAsync(updatedSession.CurrentMonth);
        }
    }

    // Proposals, votes and finished construction all change plans, so the installations on the map follow them.
    private async Task HandlePlansChangedAsync(int sessionId)
    {
        if (PlayerSessionState.CurrentGameSession?.Id == sessionId)
        {
            await RefreshInstallationsAsync(sessionId);
        }
    }

    private async Task RefreshInstallationsAsync(int sessionId)
    {
        try
        {
            var installations = await InstallationService.GetInstallationsAsync(sessionId);
            await JSRuntime.InvokeVoidAsync("uspsim2d5.renderInstallations", installations);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Game.razor: Error showing the saved installations on the map.");
        }
    }

    // Placed installations count their build time in game months, so the map needs the current month.
    private async Task SyncInstallationsMonthAsync(int currentMonth)
    {
        try
        {
            await JSRuntime.InvokeVoidAsync("uspsim2d5.setInstallationsMonth", currentMonth);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Game.razor: Error passing the current month to the installations on the map.");
        }
    }

    protected void OpenNewPlanPanel()
    {
        LockErrorMessage = null;
        ActivePlan = null;
        PlanToEdit = null;
        ShowPlanAddEditPanel = true;
        _ = ClearPlanHighlightAsync();
    }

    protected async Task HandleEditPlanAsync(Plan plan)
    {
        LockErrorMessage = null;
        int currentSessionId = PlayerSessionState.CurrentPlayerSession?.Id ?? 0;

        var (success, errorMsg) = await PlanService.TryLockPlanAsync(plan.Id, currentSessionId);
        if (success)
        {
            ActivePlan = null;
            PlanToEdit = plan;
            ShowPlanAddEditPanel = true;
            await ClearPlanHighlightAsync();
        }
        else
        {
            LockErrorMessage = errorMsg;
        }
    }

    protected async Task ClosePlanAddEditPanelAsync()
    {
        if (PlanToEdit != null)
        {
            await PlanService.UnlockPlanAsync(PlanToEdit.Id);
        }

        ShowPlanAddEditPanel = false;
        PlanToEdit = null;
        await StopDrawingAsync();
    }

    protected async Task HandlePlanSavedAsync(Plan savedPlan)
    {
        ShowPlanAddEditPanel = false;
        PlanToEdit = null;
        await StopDrawingAsync();
        if (plansControlPanel != null)
        {
            await plansControlPanel.RefreshPlansAsync();
        }

        await HandlePlanSelectedAsync(savedPlan);
    }

    protected async Task HandlePlanSelectedAsync(Plan? plan)
    {
        if (ShowPlanAddEditPanel && PlanToEdit != null)
        {
            await PlanService.UnlockPlanAsync(PlanToEdit.Id);
        }

        ShowPlanAddEditPanel = false;
        PlanToEdit = null;
        await StopDrawingAsync();
        ActivePlan = plan;

        if (ActivePlan == null)
        {
            await ClearPlanHighlightAsync();
        }
        else
        {
            await HighlightPlanFeaturesAsync(ActivePlan);
        }
    }

    protected async Task ClosePlanViewAsync()
    {
        ActivePlan = null;
        await ClearPlanHighlightAsync();
    }

    private async Task HighlightPlanFeaturesAsync(Plan plan)
    {
        try
        {
            var featurePayloads = plan.Features
                .Where(f => !string.IsNullOrEmpty(f.GeoJsonGeometry))
                .Select(f => new
                {
                    geoJson = f.GeoJsonGeometry,
                    color = f.GameSessionPlannableLayer?.PlannableLayerDefinition?.DefaultColor ?? "#10b981",
                    layerName = f.GameSessionPlannableLayer?.PlannableLayerDefinition?.Name ?? "Plan Geometry",
                    category = f.GameSessionPlannableLayer?.PlannableLayerDefinition?.Category.ToString() ?? "Spatial Plan",
                    propertiesJson = f.PropertiesJson
                })
                .ToList();

            if (featurePayloads.Any())
            {
                await JSRuntime.InvokeVoidAsync("uspsim2d5.renderPlanFeatures", featurePayloads, "#10b981");
            }
            else
            {
                await ClearPlanHighlightAsync();
            }
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Game.razor: Error rendering plan feature highlight on map.");
        }
    }

    private async Task ClearPlanHighlightAsync()
    {
        try
        {
            await JSRuntime.InvokeVoidAsync("uspsim2d5.clearPlanHighlight");
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Game.razor: Error clearing plan highlight.");
        }
    }

    private async Task StopDrawingAsync()
    {
        try
        {
            await JSRuntime.InvokeVoidAsync("uspsim2d5.stopDrawing");
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "Game.razor: Error stopping drawing mode.");
        }
    }

    public void Dispose()
    {
        TeamNotifier.OnTeamAreaChanged -= HandleTeamAreaChangedAsync;
        TeamNotifier.OnMonthlyIncomePaid -= HandleMonthlyIncomePaidAsync;
        Notifier.OnGameSessionStateChanged -= HandleGameSessionStateChangedAsync;
        PlanNotifier.OnPlansChanged -= HandlePlansChangedAsync;
        _dotNetRef?.Dispose();
        _previewEventsCts.Cancel();
        _previewEventsCts.Dispose();
    }
}
