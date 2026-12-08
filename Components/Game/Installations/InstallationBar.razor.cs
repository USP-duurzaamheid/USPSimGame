using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using USPSimGame.Data.Enums;
using USPSimGame.Data.Models;

namespace USPSimGame.Components.Game.Installations;

public partial class InstallationBar : ComponentBase, IAsyncDisposable
{
    [Inject] public IJSRuntime JSRuntime { get; set; } = default!;

    [Parameter, EditorRequired] public IReadOnlyList<InstallationOption> Options { get; set; } = [];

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
        bool started = await JSRuntime.InvokeAsync<bool>("uspsim2d5.startPlacingInstallation", option.Type.ToString(), option.BuildMonths, _dotNetRef);
        PlacingOption = started ? option : null;
        ShowMessage(null);
    }

    protected async Task StopPlacingAsync()
    {
        PlacingOption = null;
        ShowMessage(null);
        await JSRuntime.InvokeVoidAsync("uspsim2d5.stopPlacingInstallation");
    }

    [JSInvokable]
    public async Task OnInstallationPlaced()
    {
        if (PlacingOption != null)
        {
            ShowMessage($"{PlacingOption.Name} placed, ready in {PlacingOption.BuildTime}");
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
