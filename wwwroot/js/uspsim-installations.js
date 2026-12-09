window.uspsim2d5 = window.uspsim2d5 || {};

// Installations placed from the build bar: pick one, then click grid dots on the map.
// Each grid dot holds at most one installation. A placed installation is saved as a proposal that
// every other team votes on; Game.razor.cs then draws the saved installations with renderInstallations.
(function () {
    const FREE_COLOR = '#439a71';
    const TAKEN_COLOR = '#e5484d';
    const BUILDING_COLOR = '#d39e00';
    // The shared-space colour: the other teams still have to vote.
    const PROPOSED_COLOR = '#7c3aed';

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

    function label(text) {
        return cached('label-' + text, function () {
            return new ol.style.Style({
                text: new ol.style.Text({
                    text: text,
                    offsetY: 26,
                    font: '700 11px Inter, sans-serif',
                    fill: new ol.style.Fill({ color: '#182c25' }),
                    stroke: new ol.style.Stroke({ color: '#ffffff', width: 3 })
                })
            });
        });
    }

    // Dark text on light team colours (such as yellow), white text on dark ones.
    function textColorOn(hex) {
        const rgb = /^#?([0-9a-f]{2})([0-9a-f]{2})([0-9a-f]{2})$/i.exec(hex || '');
        if (!rgb) return '#ffffff';
        const luminance = (0.299 * parseInt(rgb[1], 16) + 0.587 * parseInt(rgb[2], 16) + 0.114 * parseInt(rgb[3], 16)) / 255;
        return luminance > 0.6 ? '#182c25' : '#ffffff';
    }

    // Shows which team placed an installation: its name on a small pill in the team's colour.
    function teamBadge(teamName, teamColor) {
        if (!teamName) return null;
        const color = teamColor || '#60756f';
        return cached('team-' + teamName + '-' + color, function () {
            return new ol.style.Style({
                text: new ol.style.Text({
                    text: teamName,
                    offsetX: 17,
                    offsetY: -15,
                    font: '700 10px Inter, sans-serif',
                    fill: new ol.style.Fill({ color: textColorOn(color) }),
                    backgroundFill: new ol.style.Fill({ color: color }),
                    backgroundStroke: new ol.style.Stroke({ color: '#ffffff', width: 1.5 }),
                    padding: [1, 4, 0, 4]
                })
            });
        });
    }

    // The keys match InstallationStatus in Data/Enums/InstallationStatus.cs.
    function styleFor(feature) {
        const type = feature.get('installationType');
        if (feature.get('isPreview')) {
            return feature.get('isTaken') ? [ring(TAKEN_COLOR, false)] : [ring(FREE_COLOR, false), icon(type, 0.75)];
        }

        let styles;
        switch (feature.get('status')) {
            case 'Ready':
                styles = [icon(type, 1)];
                break;
            case 'Proposed':
                styles = [ring(PROPOSED_COLOR, true), icon(type, 0.55), label('vote')];
                break;
            default: {
                const monthsLeft = Math.max(1, feature.get('readyMonth') - state.currentMonth);
                styles = [ring(BUILDING_COLOR, true), icon(type, 0.55), label(monthsLeft + ' mo')];
            }
        }

        const badge = teamBadge(feature.get('teamName'), feature.get('teamColor'));
        return badge ? styles.concat(badge) : styles;
    }

    function dotKey(dot) {
        return dot[0].toFixed(2) + ',' + dot[1].toFixed(2);
    }

    // Every player uses the same dots, but a saved position went through longitude/latitude
    // and back, so compare with a tolerance of 1 cm instead of exact keys.
    function isTaken(dot) {
        return state.source.getFeatures().some(function (feature) {
            if (feature.get('isPreview')) return false;
            const position = feature.getGeometry().getCoordinates();
            return Math.abs(position[0] - dot[0]) < 0.01 && Math.abs(position[1] - dot[1]) < 0.01;
        });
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
            isTaken: isTaken(dot)
        });
        state.source.addFeature(state.preview);
    }

    function notify(dotNetRef, method) {
        const args = Array.prototype.slice.call(arguments, 2);
        dotNetRef.invokeMethodAsync.apply(dotNetRef, [method].concat(args)).catch(function () {
            // The build bar was closed in the meantime.
        });
    }

    function place(dot) {
        const dotNetRef = state.placing.dotNetRef;
        if (isTaken(dot)) {
            notify(dotNetRef, 'OnInstallationTaken');
            return;
        }

        // Shown straight away as a proposal; the saved list replaces it once it is stored.
        state.source.addFeature(new ol.Feature({
            geometry: new ol.geom.Point(dot),
            installationType: state.placing.type,
            status: 'Proposed'
        }));

        // Show the preview again only once the pointer moves to another dot.
        hidePreview();
        state.previewKey = dotKey(dot);

        const lonLat = ol.proj.toLonLat(dot);
        notify(dotNetRef, 'OnInstallationPlaced', state.placing.type, lonLat[0], lonLat[1]);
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

    // A new map (e.g. after reopening the game screen) gets its own layer.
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

    window.uspsim2d5.startPlacingInstallation = function (type, dotNetRef) {
        if (!ICONS[type] || !dotNetRef || !ensureLayer()) return false;
        window.uspsim2d5.stopPlacingInstallation();

        state.placing = { type: type, dotNetRef: dotNetRef };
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

    // Installations have no properties panel, so a click on one opens nothing. The tolerance also
    // covers the plan point that a finished installation leaves under its icon.
    window.uspsim2d5.isInstallationAtPixel = function (pixel) {
        if (!state.map || !state.layer) return false;
        return state.map.forEachFeatureAtPixel(pixel, function () {
            return true;
        }, {
            layerFilter: function (layer) { return layer === state.layer; },
            hitTolerance: 12
        }) === true;
    };

    // Draws the saved installations of every team (InstallationModel in Data/Models).
    window.uspsim2d5.renderInstallations = function (installations) {
        if (!ensureLayer()) {
            window._pendingLayersToRender.push(function () {
                window.uspsim2d5.renderInstallations(installations);
            });
            return;
        }

        const preview = state.preview;
        state.source.clear();
        (installations || []).forEach(function (installation) {
            state.source.addFeature(new ol.Feature({
                geometry: new ol.geom.Point(ol.proj.fromLonLat([installation.longitude, installation.latitude])),
                installationType: installation.type,
                status: installation.status,
                readyMonth: installation.readyMonth,
                teamName: installation.teamName,
                teamColor: installation.teamColor
            }));
        });
        if (preview) state.source.addFeature(preview);
    };

    // Moves the map to a proposed installation, so a team can see where it would go before voting.
    window.uspsim2d5.showInstallationLocation = function (longitude, latitude) {
        const map = window.activeOlMap;
        if (!map) return;
        const view = map.getView();
        view.animate({
            center: ol.proj.fromLonLat([longitude, latitude]),
            zoom: Math.max(view.getZoom() || 0, 18),
            duration: 600
        });
    };

    // Called when the game month changes, so construction sites show how long they still take.
    window.uspsim2d5.setInstallationsMonth = function (month) {
        state.currentMonth = month;
        if (state.layer) state.layer.changed();
    };
})();
