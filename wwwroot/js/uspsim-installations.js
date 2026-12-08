window.uspsim2d5 = window.uspsim2d5 || {};

// Installations placed from the build bar: pick one, then click grid dots on the map.
// Each grid dot holds at most one installation. A placed installation stays under construction
// until its build time (in game months) has passed. They only live on this screen for now:
// saving them is backend work.
(function () {
    const FREE_COLOR = '#439a71';
    const TAKEN_COLOR = '#e5484d';
    const BUILDING_COLOR = '#d39e00';

    // The keys match InstallationType in Data/Enums/InstallationType.cs.
    const ICONS = {
        SolarPanel: svgIcon(
            '<rect x="2" y="4" width="20" height="16" rx="2" fill="#1d4ed8" stroke="#ffffff" stroke-width="1.5"/>' +
            '<path d="M2.75 12h18.5M8.7 4.75v14.5M15.3 4.75v14.5" stroke="#93c5fd" stroke-width="1"/>'),
        ChargingPoint: svgIcon(
            '<circle cx="12" cy="12" r="10.25" fill="#0f9d6b" stroke="#ffffff" stroke-width="1.5"/>' +
            '<path d="M13 5 7.5 13h4l-1 6 5.5-8h-4z" fill="#ffffff"/>')
    };

    const state = {
        map: null,
        source: null,
        layer: null,
        preview: null,
        previewKey: null,
        interaction: null,
        placing: null,
        currentMonth: 0
    };

    function svgIcon(body) {
        const svg = '<svg xmlns="http://www.w3.org/2000/svg" width="24" height="24" viewBox="0 0 24 24">' + body + '</svg>';
        return 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
    }

    // Styles are made once per look and reused on every render.
    const styleCache = {};

    function cached(key, create) {
        if (!styleCache[key]) styleCache[key] = create();
        return styleCache[key];
    }

    function icon(type, opacity) {
        return cached('icon-' + type + '-' + opacity, function () {
            return new ol.style.Style({
                image: new ol.style.Icon({ src: ICONS[type], width: 24, height: 24, opacity: opacity })
            });
        });
    }

    function ring(color, dashed) {
        return cached('ring-' + color + '-' + dashed, function () {
            return new ol.style.Style({
                image: new ol.style.Circle({
                    radius: 18,
                    fill: new ol.style.Fill({ color: window.uspsim2d5.hexToRgba(color, 0.18) }),
                    stroke: new ol.style.Stroke({ color: color, width: dashed ? 2 : 3, lineDash: dashed ? [4, 3] : undefined })
                })
            });
        });
    }

    function monthsLeftLabel(monthsLeft) {
        return cached('label-' + monthsLeft, function () {
            return new ol.style.Style({
                text: new ol.style.Text({
                    text: monthsLeft + ' mo',
                    offsetY: 26,
                    font: '700 11px Inter, sans-serif',
                    fill: new ol.style.Fill({ color: '#182c25' }),
                    stroke: new ol.style.Stroke({ color: '#ffffff', width: 3 })
                })
            });
        });
    }

    function styleFor(feature) {
        const type = feature.get('installationType');
        if (feature.get('isPreview')) {
            return feature.get('isTaken') ? [ring(TAKEN_COLOR, false)] : [ring(FREE_COLOR, false), icon(type, 0.75)];
        }

        const monthsLeft = feature.get('readyMonth') - state.currentMonth;
        if (monthsLeft <= 0) return icon(type, 1);
        return [ring(BUILDING_COLOR, true), icon(type, 0.55), monthsLeftLabel(monthsLeft)];
    }

    function dotKey(dot) {
        return dot[0].toFixed(2) + ',' + dot[1].toFixed(2);
    }

    function isTaken(key) {
        return !!state.source.getFeatureById(key);
    }

    function hidePreview() {
        if (state.preview && state.source) state.source.removeFeature(state.preview);
        state.preview = null;
        state.previewKey = null;
    }

    function showPreview(dot) {
        const key = dotKey(dot);
        if (state.previewKey === key) return;
        hidePreview();
        state.previewKey = key;

        state.preview = new ol.Feature({
            geometry: new ol.geom.Point(dot),
            installationType: state.placing.type,
            isPreview: true,
            isTaken: isTaken(key)
        });
        state.source.addFeature(state.preview);
    }

    function notify(dotNetRef, method) {
        dotNetRef.invokeMethodAsync(method).catch(function () {
            // The build bar was closed in the meantime.
        });
    }

    function place(dot) {
        const key = dotKey(dot);
        const dotNetRef = state.placing.dotNetRef;
        if (isTaken(key)) {
            notify(dotNetRef, 'OnInstallationTaken');
            return;
        }

        const installation = new ol.Feature({
            geometry: new ol.geom.Point(dot),
            installationType: state.placing.type,
            readyMonth: state.currentMonth + state.placing.buildMonths
        });
        installation.setId(key);
        state.source.addFeature(installation);

        // Show the preview again only once the pointer moves to another dot.
        hidePreview();
        state.previewKey = key;
        notify(dotNetRef, 'OnInstallationPlaced');
    }

    function createInteraction() {
        return new ol.interaction.Interaction({
            handleEvent: function (evt) {
                if (!state.placing || !evt.coordinate) return true;

                if (evt.type === 'pointermove' && !evt.dragging) {
                    showPreview(window.uspsim2d5.nearestGridDot(evt.coordinate));
                } else if (evt.type === 'click') {
                    place(window.uspsim2d5.nearestGridDot(evt.coordinate));
                    return false;
                } else if (evt.type === 'dblclick') {
                    // Clicking dots quickly must not zoom the map.
                    return false;
                }
                return true;
            }
        });
    }

    function onKeyDown(evt) {
        if (evt.key !== 'Escape' || !state.placing) return;
        const dotNetRef = state.placing.dotNetRef;
        window.uspsim2d5.stopPlacingInstallation();
        notify(dotNetRef, 'OnPlacingStopped');
    }

    // A new map (e.g. after reopening the game screen) starts without installations.
    function ensureLayer() {
        const map = window.activeOlMap;
        if (!map) return false;
        if (state.map === map) return true;

        state.map = map;
        state.source = new ol.source.Vector();
        state.layer = new ol.layer.Vector({ source: state.source, style: styleFor, zIndex: 997 });
        state.preview = null;
        state.previewKey = null;
        map.addLayer(state.layer);
        map.getViewport().addEventListener('pointerleave', hidePreview);
        return true;
    }

    window.uspsim2d5.startPlacingInstallation = function (type, buildMonths, dotNetRef) {
        if (!ICONS[type] || !dotNetRef || !ensureLayer()) return false;
        window.uspsim2d5.stopPlacingInstallation();

        state.placing = { type: type, buildMonths: buildMonths, dotNetRef: dotNetRef };
        state.interaction = createInteraction();
        state.map.addInteraction(state.interaction);
        state.map.getViewport().style.cursor = 'crosshair';
        document.addEventListener('keydown', onKeyDown);
        return true;
    };

    window.uspsim2d5.stopPlacingInstallation = function () {
        if (state.interaction && state.map) state.map.removeInteraction(state.interaction);
        if (state.map) state.map.getViewport().style.cursor = '';
        state.interaction = null;
        state.placing = null;
        hidePreview();
        document.removeEventListener('keydown', onKeyDown);
    };

    window.uspsim2d5.isPlacingInstallation = function () {
        return !!state.placing;
    };

    // Called when the game month changes, so construction sites turn into finished installations.
    window.uspsim2d5.setInstallationsMonth = function (month) {
        state.currentMonth = month;
        if (state.layer) state.layer.changed();
    };
})();
