using Microsoft.AspNetCore.Components;
using USPSimGame.Services;
using USPSimGame.Services.Auth;
using USPSimGame.Services.PlayerSessions;
using USPSimGame.Services.GameSessions;
using USPSimGame.Services.Teams;
using USPSimGame.Services.Plans;
using Microsoft.AspNetCore.Components.Authorization;
using System.ComponentModel;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace USPSimGame.Components.Creator.Sessions;

public partial class CreatorHeader
{
    [Parameter]
    public required AuthenticationState Authstate { get; set; }


}
