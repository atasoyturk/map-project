---
paths:
  - "BackendApi.Tests/**"
---
# Backend tests

- `BackendApi.Tests/` (repo root, xUnit): integration tests through HTTP against a real PostGIS container (Testcontainers, `postgis/postgis:18-3.6`).
- `Infrastructure/ApiFixture` starts one container + `ApiFactory` (WebApplicationFactory) per run; schema via `Migrate` (the full migration chain). Respawn resets data before each test; seed tables are kept.
- `ApiFactory` uses the `Testing` environment (no user-secrets), a test JWT key, the container connection string, `FakeOsrmService`, `FakeOverpassClient` and `FakeGeoServerHandler` (records the CQL filter).
- New test classes inherit `ApiTestBase` (`CreateUserAsync(roleIds, directPermissions)` returns a logged-in client).
- Run: see root CLAUDE.md Commands.
- New test class: read ApiTestBase and one similar test in full; find other patterns with Grep, don't read whole test files.
- Failing-first run: run only the new class, one run, output filtered to failed test names + Expected/Actual lines.
