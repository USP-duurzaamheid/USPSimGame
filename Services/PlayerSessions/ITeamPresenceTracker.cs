namespace USPSimGame.Services.PlayerSessions;

// Every organization is played by one person, so a team can only be joined while nobody plays for it.
// A player is identified by their PlayerSessionState: one per browser tab (Blazor circuit).
public interface ITeamPresenceTracker
{
    // Raised when a team is taken or freed, so the team picker can update.
    event Action? OnChanged;

    // Claims the team for this player; false when someone else already plays for it.
    bool TryClaim(int teamId, PlayerSessionState player);

    void Release(PlayerSessionState player);

    // True when someone other than this player plays for the team.
    bool IsTaken(int teamId, PlayerSessionState player);

    // True when anyone plays for the team right now.
    bool HasPlayer(int teamId);
}
