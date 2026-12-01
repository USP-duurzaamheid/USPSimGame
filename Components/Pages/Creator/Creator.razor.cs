using Microsoft.AspNetCore.Components;
using USPSimGame.Data.Entities;
using USPSimGame.Services;
using USPSimGame.Services.Auth;
using USPSimGame.Services.PlayerSessions;
using USPSimGame.Services.GameSessions;
using USPSimGame.Services.Teams;
using USPSimGame.Services.Plans;
using Microsoft.AspNetCore.Components.Authorization;

namespace USPSimGame.Components.Pages.Creator;

public partial class Creator : ComponentBase, IDisposable
{

    [Inject]
    private AuthenticationStateProvider AuthProvider { get; set; } = default!;

    public required AuthenticationState AuthState { get; set; } = default!;

    [Inject]
    public CreatorAuthState LegacyAuth { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        AuthState = await AuthProvider.GetAuthenticationStateAsync();
    }

    protected override void OnInitialized()
    {
        LegacyAuth.OnStateChanged += StateHasChanged;
    }

    protected void HandleLoginSuccess(User user)
    {
        LegacyAuth.LogIn(user);
    }



    public void Dispose()
    {
        LegacyAuth.OnStateChanged -= StateHasChanged;
    }
}
