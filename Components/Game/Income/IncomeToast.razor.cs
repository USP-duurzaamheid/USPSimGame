using Microsoft.AspNetCore.Components;

namespace USPSimGame.Components.Game.Income;

public partial class IncomeToast : ComponentBase
{
    [Parameter, EditorRequired] public double Amount { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }
}
