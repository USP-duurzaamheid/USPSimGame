using Microsoft.AspNetCore.Components.Server.Circuits;

namespace USPSimGame.Services.PlayerSessions;

// Frees a player's team as soon as their browser tab disconnects (closed, reloaded, laptop shut), so a team
// never stays locked by someone who left. If the same tab reconnects, it takes its team back when still free.
public class TeamPresenceCircuitHandler : CircuitHandler
{
    private readonly ITeamPresenceTracker _tracker;
    private readonly PlayerSessionState _player;

    public TeamPresenceCircuitHandler(ITeamPresenceTracker tracker, PlayerSessionState player)
    {
        _tracker = tracker;
        _player = player;
    }

    public override Task OnConnectionDownAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        _tracker.Release(_player);
        return Task.CompletedTask;
    }

    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        if (_player.CurrentTeam is { } team)
        {
            _tracker.TryClaim(team.Id, _player);
        }
        return Task.CompletedTask;
    }

    public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        _tracker.Release(_player);
        return Task.CompletedTask;
    }
}
