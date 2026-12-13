using USPSimGame.Data.Enums;

namespace USPSimGame.Data.Models;

public class InstallationOption
{
    public InstallationType Type { get; set; }
    public string Name { get; set; } = string.Empty;
    public string PluralName { get; set; } = string.Empty;
    public string Icon { get; set; } = "bi-question-diamond-fill";
    public int BuildMonths { get; set; }

    // Campus Credits it costs; the plannable layer of the installation charges the same amount.
    public int Cost { get; set; }

    // How many a team can have on the map at once: proposed, under construction or ready.
    public int MaxPerTeam { get; set; }

    public string BuildTime => BuildMonths == 1 ? "1 month" : $"{BuildMonths} months";
}
