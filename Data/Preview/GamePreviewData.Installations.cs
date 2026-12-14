using USPSimGame.Data.Enums;
using USPSimGame.Data.Models;

namespace USPSimGame.Data.Preview;

public static partial class GamePreviewData
{
    // The MVP installations, build times and costs from the Game Journey design document (v5.1).
    // Each team can have at most two solar panels and two charging points on the map.
    public static readonly IReadOnlyList<InstallationOption> PreviewInstallationOptions =
    [
        new() { Type = InstallationType.SolarPanel, Name = "Solar panel", PluralName = "solar panels", Icon = "bi-sun-fill", BuildMonths = 1, Cost = 30, MaxPerTeam = 2 },
        new() { Type = InstallationType.ChargingPoint, Name = "Charging point", PluralName = "charging points", Icon = "bi-ev-station-fill", BuildMonths = 2, Cost = 10, MaxPerTeam = 2 }
    ];
}
