using USPSimGame.Data.Enums;

namespace USPSimGame.Data.Models;

// A proposal to place an installation, as one team sees it in its build request pop-up.
public class BuildRequestModel
{
    public int PlanId { get; set; }
    public InstallationType Type { get; set; }

    // The other team: the one that proposes it, or the one that declined this team's proposal.
    public string TeamName { get; set; } = string.Empty;

    public double Longitude { get; set; }
    public double Latitude { get; set; }
}
