using System.Text.Json;
using USPSimGame.Data.Models;

namespace USPSimGame.Data.Preview;

public static partial class GamePreviewData
{
    // For now all ground on the map is shared: one shared zone that covers the whole play area.
    // Later the backend decides per build cell whether it lies in a shared zone.
    public static IReadOnlyList<SharedZoneModel> PreviewSharedZones(double centerLongitude, double centerLatitude)
    {
        // The same 5 x 5 km square as restrictToPlayArea in wwwroot/js/uspsim-core.js, worked out in
        // Web Mercator (the map's projection) like the map does, so the zone ends exactly at the map edge.
        const double playAreaSideMeters = 5000;
        const double earthRadiusMeters = 6378137;

        double centerX = earthRadiusMeters * centerLongitude * Math.PI / 180;
        double centerY = earthRadiusMeters * Math.Log(Math.Tan(Math.PI / 4 + centerLatitude * Math.PI / 360));
        double half = playAreaSideMeters / 2 * Math.Cosh(centerY / earthRadiusMeters);

        double ToLongitude(double x) => x / earthRadiusMeters * 180 / Math.PI;
        double ToLatitude(double y) => Math.Atan(Math.Sinh(y / earthRadiusMeters)) * 180 / Math.PI;

        double west = ToLongitude(centerX - half);
        double east = ToLongitude(centerX + half);
        double south = ToLatitude(centerY - half);
        double north = ToLatitude(centerY + half);

        var playArea = new
        {
            type = "Polygon",
            coordinates = new[]
            {
                new[] { new[] { west, south }, new[] { east, south }, new[] { east, north }, new[] { west, north }, new[] { west, south } }
            }
        };

        return [new SharedZoneModel { AreaGeoJson = JsonSerializer.Serialize(playArea) }];
    }
}
