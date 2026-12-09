// Map of the markets (ADR 0020). Only on the markets page: when a [data-market-map] element
// is on the page, Leaflet's script is loaded from this site (lib/leaflet) and the tiles from
// openstreetmap.org. Markers come from data-markets (rendered by the server); a marker's
// popup has the favourite switch (it submits the row's form below the map) and directions.
// Moving the map shows "Search this area", which posts the map centre (rounded to about
// 1 km, like the location) and a radius covering the visible map. A tap on the map itself
// (not on a pin) offers "Add your own shop here": it fills the place of the own-shop sheet
// (MarketOwnAdd.razor, wish 48f) and opens it.
(() => {
    const SWISS = [[45.8, 5.95], [47.85, 10.5]];
    const VIEW_KEY = 'dao-market-map-view';
    const EXTERNAL = '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M14 4h6v6"/><path d="M20 4l-9 9"/><path d="M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/></svg>';
    const HEART = '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 20s-7.5-4.6-7.5-10.2A4.3 4.3 0 0 1 12 7.1a4.3 4.3 0 0 1 7.5 2.7C19.5 15.4 12 20 12 20z"/></svg>';
    let map = null;
    let leaflet = null;

    // The stylesheet is a <link> in MarketMap.razor; only the script is loaded here, once.
    const load = el => leaflet ??= new Promise((resolve, reject) => {
        const js = document.createElement('script');
        js.src = el.dataset.leafletJs;
        js.onload = () => resolve(window.L);
        js.onerror = () => { leaflet = null; reject(new Error('leaflet')); };
        document.head.append(js);
    });

    const savedView = () => {
        try { return JSON.parse(sessionStorage.getItem(VIEW_KEY) ?? 'null'); } catch { return null; }
    };

    const popup = (el, m) => {
        const box = document.createElement('div');
        box.className = 'market-pop';
        const name = document.createElement('strong');
        name.className = 'market-pop__name';
        name.textContent = m.name;
        const meta = document.createElement('span');
        meta.className = 'market-pop__meta';
        meta.textContent = m.meta;
        const actions = document.createElement('div');
        actions.className = 'market-pop__actions';
        const row = document.getElementById(m.row);
        const fav = document.createElement('button');
        fav.type = 'button';
        fav.className = `btn btn--secondary market-pop__fav${m.fav ? ' market-pop__fav--on' : ''}`;
        fav.innerHTML = HEART; // static markup, no data in it
        fav.append(el.dataset.textFavourite);
        fav.setAttribute('aria-pressed', m.fav ? 'true' : 'false');
        fav.addEventListener('click', () => row?.querySelector('form')?.requestSubmit());
        const route = document.createElement('a');
        route.className = 'market-pop__route';
        route.href = `https://maps.apple.com/?daddr=${m.lat},${m.lon}&q=${encodeURIComponent(m.name)}`;
        route.target = '_blank';
        route.rel = 'noopener noreferrer';
        route.textContent = el.dataset.textRoute;
        route.insertAdjacentHTML('beforeend', EXTERNAL); // static markup
        // The switch submits the row's form; without a row (no list rendered) leave it out.
        // An own shop is deleted when taken off: that goes through the row's confirm step.
        if (!m.own && row?.querySelector('form')) actions.append(fav);
        actions.append(route);
        box.append(name, meta, actions);
        return box;
    };

    // "Add your own shop here": the place goes into the sheet's form, then the sheet opens.
    const ownHere = (el, latlng) => {
        const sheet = document.querySelector('[data-market-own]');
        const form = sheet?.querySelector('form');
        if (!form) return null;
        const add = document.createElement('button');
        add.type = 'button';
        add.className = 'btn btn--secondary market-pop__own';
        add.textContent = el.dataset.textOwn;
        add.addEventListener('click', () => {
            const c = latlng.wrap();
            form.elements.lat.value = c.lat.toFixed(5);
            form.elements.lon.value = c.lng.toFixed(5);
            sheet.querySelector('[data-market-own-place]').hidden = true;
            sheet.querySelector('[data-market-own-placed]').hidden = false;
            map?.closePopup();
            sheet.showPopover();
            form.elements.name.focus();
        });
        return add;
    };

    const init = async () => {
        if (map) { map.remove(); map = null; }
        const el = document.querySelector('[data-market-map]');
        if (!el) return;
        let L;
        try { L = await load(el); } catch { el.classList.add('market-map--failed'); return; } // the lists still work
        if (!el.isConnected || map) return;

        const canvas = el.querySelector('.market-map__canvas');
        const form = el.querySelector('.market-map__search');
        const markets = JSON.parse(el.dataset.markets || '[]');
        map = L.map(canvas, { zoomControl: true, attributionControl: true });
        el.leafletMap = map; // for tests
        map.attributionControl.setPrefix(false);
        L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
            maxZoom: 19,
            attribution: `<a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener noreferrer">${el.dataset.textTiles}</a>`,
        }).addTo(map);

        // A 44 px tap target around a small dot (styled in app.css, tokens for both themes).
        const pin = fav => L.divIcon({
            className: `market-pin${fav ? ' market-pin--fav' : ''}`,
            html: '<span class="market-pin__dot"></span>',
            iconSize: [44, 44],
            iconAnchor: [22, 22],
            popupAnchor: [0, -12],
        });
        const found = [];
        const points = markets.map(m => {
            L.marker([m.lat, m.lon], { icon: pin(m.fav), title: m.name, keyboard: true, zIndexOffset: m.fav ? 1000 : 0 })
                .bindPopup(() => popup(el, m), { closeButton: false, maxWidth: 240, autoPanPaddingTopLeft: [56, 24] })
                .addTo(map);
            if (m.found) found.push([m.lat, m.lon]);
            return [m.lat, m.lon];
        });

        // The last view comes back after a favourite toggle; a new load fits its results.
        const loadedAt = el.dataset.loadedAt ?? '';
        const view = savedView();
        if (view && view.loadedAt === loadedAt) map.setView(view.center, view.zoom);
        else if (found.length || points.length) map.fitBounds(found.length ? found : points, { padding: [24, 24], maxZoom: 15 });
        else map.fitBounds(SWISS);

        // A tap that only closes an open popup does not offer a new shop.
        let closedAt = 0;
        map.on('popupclose', () => { closedAt = Date.now(); });
        map.on('click', e => {
            if (Date.now() - closedAt < 400) return;
            const add = ownHere(el, e.latlng);
            if (add) L.popup({ closeButton: false, maxWidth: 240, autoPanPaddingTopLeft: [56, 24] }).setLatLng(e.latlng).setContent(add).openOn(map);
        });

        // An open popup covers the search button's place: hide it meanwhile.
        map.on('popupopen', () => el.classList.add('market-map--popup'));
        map.on('popupclose', () => el.classList.remove('market-map--popup'));

        // Only a move by the person offers the search: not the first fit, not a popup's
        // auto-pan, not a resize. Input on the map itself (not on a pin or popup) counts.
        let byPerson = false;
        const touched = e => {
            if (!(e.target instanceof Element) || !e.target.closest('.leaflet-marker-icon, .leaflet-popup')) byPerson = true;
        };
        for (const type of ['pointerdown', 'wheel', 'keydown']) canvas.addEventListener(type, touched, { passive: true, capture: true });
        map.on('moveend', () => {
            const c = map.getCenter();
            sessionStorage.setItem(VIEW_KEY, JSON.stringify({ loadedAt, center: [c.lat, c.lng], zoom: map.getZoom() }));
            if (byPerson) form.hidden = false;
            byPerson = false; // a later auto-pan does not count
        });
        form.addEventListener('submit', () => {
            const c = map.getCenter().wrap(); // after panning across the date line
            const max = Number(el.dataset.maxRadius) || 25000;
            form.elements.lat.value = c.lat.toFixed(2);
            form.elements.lon.value = c.lng.toFixed(2);
            form.elements.radius.value = String(Math.min(max, Math.round(c.distanceTo(map.getBounds().getNorthEast()))));
        }, true);
    };

    const start = () => {
        init();
        window.Blazor?.addEventListener('enhancedload', init);
    };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
    else start();
})();
