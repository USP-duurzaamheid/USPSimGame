using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using USPSimGame.Data.Models;

namespace USPSimGame.Components.Game.Dilemmas;

public partial class DilemmaCompletedPopup : ComponentBase
{
    [Parameter, EditorRequired] public DilemmaModel Dilemma { get; set; } = default!;
    [Parameter] public EventCallback OnClose { get; set; }
    [Parameter] public EventCallback OnViewDilemmas { get; set; }

    private ElementReference primaryButton;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            await primaryButton.FocusAsync();
        }
    }

    protected Task CloseAsync() => OnClose.InvokeAsync();

    protected async Task HandleKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Escape")
        {
            await CloseAsync();
        }
    }
}
