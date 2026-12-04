# Local DB restore (destructive: overwrites the database). Usage: .\scripts\restore.ps1 <backup file>
# Stop the backend first. Backups come from scripts\backup.ps1.

param([Parameter(Mandatory)][string]$File)

if (-not (Test-Path $File)) { Write-Error "Backup file not found: $File"; exit 1 }

$bin = 'C:\Program Files\PostgreSQL\18\bin'
$line = dotnet user-secrets list --project "$PSScriptRoot\..\BackendApi" |
  Where-Object { $_ -like 'ConnectionStrings:*' } | Select-Object -First 1
if (-not $line) { Write-Error 'Connection string not found in user-secrets.'; exit 1 }

$kv = @{}
foreach ($p in ($line -split ' = ', 2)[1].Split(';')) {
  if ($p -match '^\s*([^=]+?)\s*=\s*(.*)$') { $kv[$matches[1].ToLower()] = $matches[2] }
}
$dbHost = if ($kv['host']) { $kv['host'] } else { $kv['server'] }
$port   = if ($kv['port']) { $kv['port'] } else { '5432' }
$user   = if ($kv['username']) { $kv['username'] } else { $kv['user id'] }

$env:PGPASSWORD = $kv['password']
try {
  & "$bin\pg_restore.exe" -h $dbHost -p $port -U $user -d $kv['database'] --clean --if-exists $File
  if ($LASTEXITCODE -ne 0) { Write-Error "pg_restore failed (exit $LASTEXITCODE)."; exit 1 }
} finally {
  Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue
}
Write-Host "Restore OK: $File"
