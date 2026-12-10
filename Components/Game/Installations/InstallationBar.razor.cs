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

    // Placing is switched off while a development plan is being drawn, so a map click means one thing.
    [Parameter] public bool Disabled { get; set; }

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
    }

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
        PlacingOption = null;
        ShowMessage(null);
        await JSRuntime.InvokeVoidAsync("uspsim2d5.stopPlacingInstallation");
    }

    // All ground is shared, so a placed installation is saved as a proposal the other teams vote on.
    // The map says which type it placed, in case the player switched type just before the click.
    [JSInvokable]
    public async Task OnInstallationPlaced(InstallationType type, double longitude, double latitude)
    {
        var option = Options.FirstOrDefault(o => o.Type == type);
        if (option == null) return;

        bool saved;
        try
        {
            saved = await InstallationService.ProposeInstallationAsync(GameSessionId, TeamId, option.Type, option.Name, longitude, latitude);
        }
        catch (Exception ex)
        {
            Logger.LogWarning(ex, "InstallationBar: Error saving the placed {Type}.", option.Type);
            saved = false;
        }
        ShowMessage(saved ? $"{option.Name} proposed, the other teams vote on it" : $"Could not save the {option.Name.ToLowerInvariant()}, try again", isError: !saved);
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
