using USPSimGame.Data.Enums;
using USPSimGame.Data.Models;

namespace USPSimGame.Data.Preview;

public static partial class GamePreviewData
{
    // The MVP installations and build times from the Game Journey design document (v5.1).
    public static readonly IReadOnlyList<InstallationOption> PreviewInstallationOptions =
    [
        new() { Type = InstallationType.SolarPanel, Name = "Solar panel", PluralName = "solar panels", Icon = "bi-sun-fill", BuildMonths = 1 },
        new() { Type = InstallationType.ChargingPoint, Name = "Charging point", PluralName = "charging points", Icon = "bi-ev-station-fill", BuildMonths = 2 }
    ];
}
