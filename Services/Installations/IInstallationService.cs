using USPSimGame.Data.Enums;
using USPSimGame.Data.Models;

namespace USPSimGame.Services.Installations;

public interface IInstallationService
{
    // Saves an installation placed on the map as a proposal that every other team votes on,
    // unless the team already has as many of it as it may place.
    Task<InstallationProposalResult> ProposeInstallationAsync(int gameSessionId, int teamId, InstallationOption option, double longitude, double latitude);

    // Every installation in the session that is proposed, under construction or ready.
    Task<List<InstallationModel>> GetInstallationsAsync(int gameSessionId);

    // Other teams' proposals this team has not voted on yet, oldest first.
    Task<List<BuildRequestModel>> GetOpenBuildRequestsAsync(int gameSessionId, int teamId);

    // This team's proposals that another team declined since the given moment.
    Task<List<BuildRequestModel>> GetDeclinedProposalsAsync(int gameSessionId, int teamId, DateTime sinceUtc);

    // One decline cancels the proposal; once every other team in the game accepted, construction starts.
    Task VoteAsync(int planId, int teamId, bool accept);

    // Checks the open proposals again, because the players in the game change (e.g. a team left before voting).
    Task RecheckProposalsAsync(int gameSessionId);
}
