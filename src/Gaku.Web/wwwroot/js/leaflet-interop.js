import L from 'https://esm.sh/leaflet@1.9.4';

/**
 * A hiking path from OpenStreetMap: `OsmTrailDataDto` as `LeafletInterop.RenderTrailsAsync` sends it, in camelCase.
 *
 * @typedef {Object} TrailData
 * @property {number} osmId - ID of the OSM way.
 * @property {string} name - The way's `name` tag, or `Trail <osmId>` when it has none.
 * @property {string|null} surface - The way's `surface` tag, or `null` when it has none.
 * @property {string|null} difficulty - The way's raw `sac_scale` tag (`hiking`, `mountain_hiking`, …), or `null`
 *     when it has none.
 * @property {{latitude: number, longitude: number}[]} path - Points of the way in order, WGS-84.
 */

/**
 * Maps created by {@link initMap}, keyed by the ID of their container element, so one page can hold several maps.
 *
 * @type {Object<string, {map: L.Map, trailLayers: L.LayerGroup}>}
 */
const maps = {};

/**
 * Creates a Leaflet map in the given element and registers it under the element ID.
 * A map already registered under the same ID is removed first.
 *
 * @param {string} elementId - ID of the container element.
 * @param {number} lat - Centre latitude, WGS-84.
 * @param {number} lon - Centre longitude, WGS-84.
 * @param {number} zoom - Initial zoom level, 0–19.
 */
export function initMap(elementId, lat, lon, zoom) {
    maps[elementId]?.map.remove();

    const map = L.map(elementId).setView([lat, lon], zoom);

    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors',
        maxZoom: 19
    }).addTo(map);

    maps[elementId] = { map, trailLayers: L.layerGroup().addTo(map) };
}

/**
 * Replaces the trails drawn on a map with the given ones, one polyline per trail, coloured by difficulty.
 * Clicking a trail opens a popup with its name and surface.
 * Does nothing when no map is registered under the element ID; trails with fewer than two points are skipped.
 *
 * @param {string} elementId - ID of the map's container element.
 * @param {TrailData[]} trails - Trails to draw.
 */
export function renderTrails(elementId, trails) {
    const instance = maps[elementId];
    if (!instance) return;

    instance.trailLayers.clearLayers();

    for (const trail of trails) {
        if ((trail.path?.length ?? 0) < 2) continue;

        const latLngs = trail.path.map(p => [p.latitude, p.longitude]);

        const line = L.polyline(latLngs, {
            color: difficultyColor(trail.difficulty),
            weight: 3,
            opacity: 0.8
        });

        line.bindPopup(() => buildTrailPopup(trail));

        instance.trailLayers.addLayer(line);
    }
}

/**
 * Moves a map to a new centre and zoom level.
 * Does nothing when no map is registered under the element ID.
 *
 * @param {string} elementId - ID of the map's container element.
 * @param {number} lat - Centre latitude, WGS-84.
 * @param {number} lon - Centre longitude, WGS-84.
 * @param {number} zoom - Zoom level, 0–19.
 */
export function setView(elementId, lat, lon, zoom) {
    maps[elementId]?.map.setView([lat, lon], zoom);
}

/**
 * Removes a map with its layers and unregisters it.
 * Does nothing when no map is registered under the element ID.
 *
 * @param {string} elementId - ID of the map's container element.
 */
export function destroyMap(elementId) {
    maps[elementId]?.map.remove();
    delete maps[elementId];
}

function difficultyColor(difficulty) {
    switch (difficulty?.toLowerCase()) {
        case 'easy':        return '#22c55e';
        case 'moderate':    return '#f59e0b';
        case 'hard':        return '#ef4444';
        case 'expert':      return '#7c3aed';
        default:            return '#3b82f6';
    }
}

/**
 * Builds the popup content of a trail: its name and, when known, its surface.
 *
 * Name and surface come from OSM, which anyone can edit. 
 * They must be inserted as text nodes instead of HTML, so markup in them cannot run.
 * 
 * @param {TrailData} trail - The trail the popup belongs to.
 * @returns {HTMLElement} The popup content.
 */
function buildTrailPopup(trail) {
    const container = document.createElement('div');

    const name = document.createElement('strong');
    name.textContent = trail.name || 'Unnamed path';
    container.append(name);

    if (trail.surface) {
        container.append(document.createElement('br'), `Surface: ${trail.surface}`);
    }

    return container;
}

