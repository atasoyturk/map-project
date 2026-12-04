# AtaGIS

A chain business choosing where to open its next branch has to weigh many location factors at once,
usually spread across separate tools and spreadsheets.
AtaGIS is a web GIS portal for site selection: it brings this location analysis onto one interactive map
so candidate sites can be compared on the same basis.

## Stack
- **Backend:** ASP.NET Core 8, EF Core with NetTopologySuite, PostgreSQL + PostGIS
- **Frontend:** React 19, TypeScript, Vite, OpenLayers, Tailwind CSS
- **Map services:** GeoServer (WMS/WFS), OSRM, Overpass and Nominatim (OpenStreetMap)

## Engineering
- **Integration tests** run through the HTTP API against a real PostGIS database in Docker (xUnit + Testcontainers),
  with external services replaced by fakes
- **Frontend tests:** Vitest unit tests and Playwright end-to-end tests
- **CI** (GitHub Actions) builds and tests backend and frontend on every push and pull request
- **Locked dependencies:** NuGet lock files restored in locked mode, `npm ci` from `package-lock.json`
- **Security process:** private vulnerability reporting, a security checklist in code review,
  secrets kept out of the repository, and local OWASP ZAP scans

## Status
Prototype under active development; not deployed.

## License
All rights reserved. No license is granted to use, copy or install this code.

## Security
To report a vulnerability, see [SECURITY.md](SECURITY.md).
