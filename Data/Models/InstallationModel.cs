using USPSimGame.Data.Enums;

namespace USPSimGame.Data.Models;

// An installation on the map, as every team sees it.
public class InstallationModel
{
    public InstallationType Type { get; set; }
    public InstallationStatus Status { get; set; }
    public double Longitude { get; set; }
    public double Latitude { get; set; }

    // The team that placed it, shown as a small label in the team's colour.
    public int TeamId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public string TeamColor { get; set; } = string.Empty;

    // The game month in which construction is finished.
    public int ReadyMonth { get; set; }
}
