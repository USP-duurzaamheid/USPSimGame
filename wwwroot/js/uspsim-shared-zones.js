window.uspsim2d5 = window.uspsim2d5 || {};

// Shared zones: ground that every team builds on together, so placing an installation there
// needs a vote by the other teams. Game.razor.cs passes the zones in (preview data for now).
(function () {
    const ZONE_COLOR = '#7c3aed';

    const ZONE_STYLE = new ol.style.Style({
        fill: new ol.style.Fill({ color: window.uspsim2d5.hexToRgba(ZONE_COLOR, 0.1) }),
        stroke: new ol.style.Stroke({ color: ZONE_COLOR, width: 3, lineDash: [10, 6] })
    });

    const state = { map: null, source: null, layer: null };

    // A new map (e.g. after reopening the game screen) gets its own layer, visible again.
    function ensureLayer(map) {
        if (state.map === map) return;

        state.map = map;
        state.source = new ol.source.Vector();
        // Just above the base map and below every data layer, so the ground looks tinted.
        state.layer = new ol.layer.Vector({ source: state.source, style: ZONE_STYLE, zIndex: 5 });
        map.addLayer(state.layer);
    }

    window.uspsim2d5.renderSharedZones = function (zones) {
        const map = window.activeOlMap;
        if (!map) {
            window._pendingLayersToRender.push(function () {
                window.uspsim2d5.renderSharedZones(zones);
            });
            return;
        }

        ensureLayer(map);
        state.source.clear();

        const format = new ol.format.GeoJSON();
        (zones || []).forEach(function (zone) {
            try {
                state.source.addFeatures(format.readFeatures(zone.areaGeoJson, {
                    dataProjection: 'EPSG:4326',
                    featureProjection: map.getView().getProjection()
                }));
            } catch (e) {
                console.warn('[uspsim2d5] Could not read a shared zone:', e);
            }
        });
    };

    window.uspsim2d5.toggleSharedZonesVisibility = function (isVisible) {
        if (state.layer) state.layer.setVisible(isVisible);
    };

    // A shared zone is a backdrop: clicking the ground inside it should not open the feature panel.
    window.uspsim2d5.isSharedZonesLayer = function (layer) {
        return !!layer && layer === state.layer;
    };
})();
