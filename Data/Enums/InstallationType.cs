using System.Text.Json.Serialization;

namespace USPSimGame.Data.Enums;

// Sent to the map script by name (see wwwroot/js/uspsim-installations.js).
[JsonConverter(typeof(JsonStringEnumConverter<InstallationType>))]
public enum InstallationType
{
    SolarPanel,
    ChargingPoint
}
