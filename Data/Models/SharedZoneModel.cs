namespace USPSimGame.Data.Models;

// Ground that every team builds on together (the design document's "shared space").
// Placing an installation inside a shared zone needs a vote by the other teams.
public class SharedZoneModel
{
    // GeoJSON polygon in longitude/latitude (EPSG:4326), the same format as a team's area.
    public string AreaGeoJson { get; set; } = string.Empty;
}
