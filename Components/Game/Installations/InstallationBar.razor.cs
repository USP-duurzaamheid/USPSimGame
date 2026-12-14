using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using USPSimGame.Data.Enums;
using USPSimGame.Data.Models;
using USPSimGame.Services.Installations;

namespace USPSimGame.Components.Game.Installations;

public partial class InstallationBar : ComponentBase, IAsyncDisposable
{
    [Inject] public IJSRuntime JSRuntime { get; set; } = default!;
    [Inject] public IInstallationService InstallationService { get; set; } = default!;
    [Inject] public ILogger<InstallationBar> Logger { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlyList<InstallationOption> Options { get; set; } = [];
    [Parameter, EditorRequired] public int GameSessionId { get; set; }
    [Parameter, EditorRequired] public int TeamId { get; set; }

    // The team's installations on the map, counted against each option's limit.
    [Parameter] public IReadOnlyList<InstallationModel> TeamInstallations { get; set; } = [];

    // Placing is switched off while a development plan is being drawn, so a map click means one thing.
    [Parameter] public bool Disabled { get; set; }

    // The map draws a placement straight away, so it has to be drawn again when the placement is not saved.
    [Parameter] public EventCallback OnProposalRefused { get; set; }

    protected InstallationOption? PlacingOption { get; private set; }
    protected string? Message { get; private set; }
    protected bool IsMessageError { get; private set; }

    private DotNetObjectReference<InstallationBar>? _dotNetRef;

    protected override async Task OnParametersSetAsync()
    {
        if (Disabled && PlacingOption != null)
        {
            await StopPlacingAsync();
        }
        else if (PlacingOption != null && IsFull(PlacingOption))
        {
            // The last one was just placed; its message stays above the options.
            await EndPlacingAsync();
        }
    }

    protected int PlacedCount(InstallationOption option) => TeamInstallations.Count(i => i.Type == option.Type);

    protected bool IsFull(InstallationOption option) => PlacedCount(option) >= option.MaxPerTeam;

    protected static string LimitMessage(InstallationOption option) =>
        $"Your team can place {option.MaxPerTeam} {(option.MaxPerTeam == 1 ? option.Name.ToLowerInvariant() : option.PluralName)}";

    protected static string IconClass(InstallationOption option) => option.Type switch
    {
        InstallationType.SolarPanel => "installation-bar-icon--solar",
        InstallationType.ChargingPoint => "installation-bar-icon--charging",
        _ => string.Empty
    };

    protected async Task TogglePlacingAsync(InstallationOption option)
    {
        if (PlacingOption?.Type == option.Type)
        {
            await StopPlacingAsync();
            return;
        }

        _dotNetRef ??= DotNetObjectReference.Create(this);
        bool started = await JSRuntime.InvokeAsync<bool>("uspsim2d5.startPlacingInstallation", option.Type.ToString(), _dotNetRef);
        PlacingOption = started ? option : null;
        ShowMessage(null);
    }

    protected async Task StopPlacingAsync()
    {
        ShowMessage(null);
        await EndPlacingAsync();
    }

    private async Task EndPlacingAsync()
    {
        PlacingOption = null;
        await JSRuntime.InvokeVoidAsync("uspsim2d5.stopPlacingInstallation");
    }

    // All ground is shared, so a placed installation is saved as a proposal the other teams vote on.
    // The map says which type it placed, in case the player switched type just before the click.
    [JSInvokable]
    public async Task OnInstallationPlaced(InstallationType type, double longitude, double latitude)
    {
        var option = Options.FirstOrDefault(o => o.Type == type);
        if (option == null) return;

        InstallationProposalResult result;
        try
        {
            result = await InstallationService.ProposeInstallationAsync(GameSessionId, TeamId, option, longitude, latitude);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "InstallationBar: Error saving the placed {Type}.", option.Type);
            result = InstallationProposalResult.Failed;
        }

        switch (result)
        {
            case InstallationProposalResult.Proposed:
                ShowMessage($"{option.Name} proposed, the other teams vote on it");
                break;
            case InstallationProposalResult.LimitReached:
                ShowMessage(LimitMessage(option), isError: true);
                await OnProposalRefused.InvokeAsync();
                break;
            default:
                ShowMessage($"Could not save the {option.Name.ToLowerInvariant()}, try again", isError: true);
                await OnProposalRefused.InvokeAsync();
                break;
        }
        await InvokeAsync(StateHasChanged);
    }

    [JSInvokable]
    public async Task OnInstallationTaken()
    {
        ShowMessage("There is already an installation on this dot", isError: true);
        await InvokeAsync(StateHasChanged);
    }

    [JSInvokable]
    public async Task OnPlacingStopped()
    {
        PlacingOption = null;
        ShowMessage(null);
        await InvokeAsync(StateHasChanged);
    }

    // No message shows the default hint in the placing bar.
    private void ShowMessage(string? message, bool isError = false)
    {
        Message = message;
        IsMessageError = isError;
    }

    public async ValueTask DisposeAsync()
    {
        if (PlacingOption != null)
        {
            try
            {
                await JSRuntime.InvokeVoidAsync("uspsim2d5.stopPlacingInstallation");
            }
            catch (JSDisconnectedException)
            {
                // The player left the game; the map is gone too.
            }
        }

        _dotNetRef?.Dispose();
    }
}
