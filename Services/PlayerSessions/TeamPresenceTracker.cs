namespace USPSimGame.Services.PlayerSessions;

// Kept in memory on purpose: after a server restart every player has to join again anyway,
// so every team starts free.
public class TeamPresenceTracker : ITeamPresenceTracker
{
    private readonly Dictionary<PlayerSessionState, int> _teamByPlayer = new(ReferenceEqualityComparer.Instance);
    private readonly Lock _lock = new();

    public event Action? OnChanged;

    public bool TryClaim(int teamId, PlayerSessionState player)
    {
        lock (_lock)
        {
            if (IsTakenByOther(teamId, player)) return false;
            _teamByPlayer[player] = teamId;
        }
        OnChanged?.Invoke();
        return true;
    }

    public void Release(PlayerSessionState player)
    {
        bool removed;
        lock (_lock)
        {
            removed = _teamByPlayer.Remove(player);
        }
        if (removed) OnChanged?.Invoke();
    }

    public bool IsTaken(int teamId, PlayerSessionState player)
    {
        lock (_lock)
        {
            return IsTakenByOther(teamId, player);
        }
    }

    public bool HasPlayer(int teamId)
    {
        lock (_lock)
        {
            return _teamByPlayer.ContainsValue(teamId);
        }
    }

    private bool IsTakenByOther(int teamId, PlayerSessionState player) =>
        _teamByPlayer.Any(p => p.Value == teamId && !ReferenceEquals(p.Key, player));
}
