# FlowBoard — build and run locally without Docker
# Usage: .\run_local.ps1
# Prerequisites: .NET 8 SDK, Node.js, SQL Server LocalDB (included with VS)
#
# API  : http://localhost:5284   (LocalDB connection string in appsettings.json)
# UI   : http://localhost:5173

$ROOT     = $PSScriptRoot
$API_DIR  = "$ROOT\FlowBoardAPI\FlowBoardAPI"
$UI_DIR   = "$ROOT\FlowBoardUI"

function Step($msg) { Write-Host "`n==> $msg" -ForegroundColor Cyan }
function Ok($msg)   { Write-Host "    OK: $msg" -ForegroundColor Green }
function Fail($msg) { Write-Host "    FAIL: $msg" -ForegroundColor Red; exit 1 }

# ── 1. Check prerequisites ───────────────────────────────────────────────────
Step "Checking prerequisites"

dotnet --version 2>$null | Out-Null
if ($LASTEXITCODE -ne 0) { Fail "dotnet SDK not found — install .NET 8 SDK" }
Ok ".NET SDK found"

node --version 2>$null | Out-Null
if ($LASTEXITCODE -ne 0) { Fail "Node.js not found — install Node.js 18+" }
Ok "Node.js found"

# ── 2. Restore / install dependencies ───────────────────────────────────────
Step "Restoring .NET packages"
dotnet restore "$API_DIR\FlowBoardAPI.csproj"
if ($LASTEXITCODE -ne 0) { Fail "dotnet restore failed" }
Ok "NuGet packages restored"

Step "Installing npm packages"
Push-Location $UI_DIR
npm install --prefer-offline 2>&1 | Out-Null
if ($LASTEXITCODE -ne 0) { Fail "npm install failed" }
Pop-Location
Ok "npm packages installed"

# ── 3. Build API (catch compile errors early) ───────────────────────────────
Step "Building API"
dotnet build "$API_DIR\FlowBoardAPI.csproj" --no-restore -c Debug
if ($LASTEXITCODE -ne 0) { Fail "API build failed" }
Ok "API build succeeded"

# ── 4. Launch API in a new terminal window ───────────────────────────────────
Step "Starting API  →  http://localhost:5284"
Start-Process powershell -ArgumentList @(
    "-NoExit",
    "-ExecutionPolicy", "Bypass",
    "-Command",
    "Set-Location '$API_DIR'; Write-Host 'API starting...' -ForegroundColor Cyan; dotnet run --no-build"
) -WindowStyle Normal
Ok "API terminal launched"

# ── 5. Launch frontend dev server in a new terminal window ──────────────────
Step "Starting frontend  →  http://localhost:5173"
Start-Process powershell -ArgumentList @(
    "-NoExit",
    "-ExecutionPolicy", "Bypass",
    "-Command",
    "Set-Location '$UI_DIR'; Write-Host 'Frontend starting...' -ForegroundColor Cyan; npm run dev"
) -WindowStyle Normal
Ok "Frontend terminal launched"

Write-Host "`nBoth services are starting in separate windows." -ForegroundColor Green
Write-Host "  API      : http://localhost:5284" -ForegroundColor White
Write-Host "  Frontend : http://localhost:5173" -ForegroundColor White
Write-Host "`nClose the terminal windows to stop the services." -ForegroundColor DarkGray
