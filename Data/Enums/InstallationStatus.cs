using System.Text.Json.Serialization;

namespace USPSimGame.Data.Enums;

// Sent to the map script by name (see wwwroot/js/uspsim-installations.js).
[JsonConverter(typeof(JsonStringEnumConverter<InstallationStatus>))]
public enum InstallationStatus
{
    // Waiting until every other team has voted.
    Proposed,
    UnderConstruction,
    Ready
}
