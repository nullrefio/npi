# Decision M-D2: base tiles for the shortage map (plan M0, step 4)

**Decision: version 1 draws no base map.** The page is a county choropleth on the site's dark background (`#0B0B1A`): county polygons coloured by designation, a thin state outline, and nothing else. No tile server, no tile file, no third-party request.

## Why
- The plan's rule is open and keyless: the public `tile.openstreetmap.org` servers forbid heavy use, hosted tile providers need a key or billing or both, and **Google Maps is excluded** (M-D1).
- Self-hosting PMTiles is possible (one static file served by Kestrel, no tile server) but a US extract with usable detail is hundreds of MB, needs the OpenStreetMap ODbL attribution and a yearly rebuild, and adds roads and place labels to a page whose point is "which counties have a designation". The county outlines already provide the geography.
- No base map means no tile licence beyond the boundary data itself, a smaller bundle, and nothing to fail when tiles are slow (the plan's "interactive in under 2 s on a mid-range phone").

## What it costs
- No road or city context when zoomed in on a county. The county panel and the state selector carry the place names, and each county links to the provider search.
- Place labels are not drawn, so **no map font files** need to be self-hosted either (counties are labelled in the panel, not on the map).

## Licence and attribution to show on the page and About page
- County and state outlines: "Boundaries: US Census Bureau cartographic boundary files, 2024 (Connecticut counties: 2020), public domain."
- Designations: "Source: HRSA (data.hrsa.gov), as of {as-of date}."
- Map library: MapLibre GL JS, BSD-3-Clause (attribution control kept in the corner).

## If a base map is wanted later
Add a self-hosted PMTiles file behind a single style change (`style.sources`), record its ODbL attribution ("© OpenStreetMap contributors") here and in the About page, and rebuild it with the boundary vintage. Nothing else in the page depends on the choice.

**Plan step M0.5 ("stop and report if tiles can't be served within the open, keyless model") does not trigger:** with no tiles, the open and keyless model holds.
