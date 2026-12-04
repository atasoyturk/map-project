# AtaGIS frontend

Single-page map client for AtaGIS (see the [root README](../README.md)).

- React 19, TypeScript, Vite, Tailwind CSS
- OpenLayers map (EPSG:3857 view; geometry exchanged with the backend as WKT in EPSG:4326)
- Feature-based structure: `src/features/<feature>/` for feature code, `src/shared/` for code used by several features
- All backend calls go through one authenticated fetch wrapper; permission checks in the UI are UX only
- Tests: Vitest unit tests next to the source, Playwright end-to-end tests in `e2e/`
