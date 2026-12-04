# ZAP scans (local only)

`baseline.yaml` imports every operation from the dev Swagger and runs ZAP's passive rules on the responses.
Only `http://localhost:5130` is in scope; Nominatim (called by the frontend) and endpoints that call public
OSRM / Overpass are excluded. Active scan: only after the open hardening work is done.

The OpenAPI import sends real requests, including POST/PUT/DELETE, so even the baseline scan leaves
junk rows in the database.

## Run
1. Back up the database: `.\scripts\backup.ps1` and note the file from the `Backup OK` line.
2. Start the backend in Development (Swagger is dev-only): `cd BackendApi; dotnet run --launch-profile http`.
   Check that `http://localhost:5130/swagger/v1/swagger.json` opens.
3. Get a token for a **non-admin** user:
   ```powershell
   $token = (Invoke-RestMethod -Method Post -Uri http://localhost:5130/api/auth/login `
     -ContentType 'application/json' -Body '{"email":"<user>","password":"<password>"}').token
   ```
4. Run the plan from the ZAP install dir (from the repo root, same session). `ZAP_AUTH_HEADER_SITE` is the
   host name without the port; `localhost:5130` silently sends no header.
   ```powershell
   $env:ZAP_AUTH_HEADER_VALUE = "Bearer $token"
   $env:ZAP_AUTH_HEADER_SITE  = 'localhost'
   $plan = (Resolve-Path scripts\zap\baseline.yaml).Path
   Push-Location 'C:\Program Files\ZAP\Zed Attack Proxy'
   .\zap.bat -cmd -autorun $plan
   Pop-Location
   ```
   The report is written to `scripts/zap/reports/` (git-ignored).
5. Check the scan was authenticated, otherwise discard it:
   - the `requestor` job in the ZAP output has no warning (the auth probe `GET /api/poi-category/tree`
     returned 200; a 401 there means the token was not sent or has expired);
   - the backend log shows `OnTokenValidated` user queries during the scan, not only before it;
   - the report lists none of the excluded paths.
6. Clear the ZAP variables: `Remove-Item Env:ZAP_AUTH_HEADER_VALUE, Env:ZAP_AUTH_HEADER_SITE`.
   Restore the database (removes the junk rows): stop the backend, then from the repo root run
   `.\scripts\restore.ps1 '<file from the Backup OK line>'` and expect `Restore OK`.
   If it hangs, GeoServer may hold a lock: `docker stop geoserver` and retry.
7. Record each finding per root CLAUDE.md Task intake (open weaknesses → `planning/security.md`, never a public issue).
