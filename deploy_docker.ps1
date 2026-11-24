# FlowBoard — build and deploy to local Docker (via Docker Compose)
# Usage: .\deploy_docker.ps1
# Prerequisites: Docker Desktop installed and running

function Step($msg) { Write-Host "`n==> $msg" -ForegroundColor Cyan }
function Ok($msg)   { Write-Host "    OK: $msg" -ForegroundColor Green }
function Fail($msg) { Write-Host "    FAIL: $msg" -ForegroundColor Red; exit 1 }

# ── 0. Ensure Docker Desktop is running ─────────────────────────────────────
Step "Checking Docker"
docker info 2>$null | Out-Null
if ($LASTEXITCODE -ne 0) {
    Write-Host "    Docker not running — starting Docker Desktop..." -ForegroundColor Yellow
    $dockerExe = "C:\Program Files\Docker\Docker\Docker Desktop.exe"
    if (-not (Test-Path $dockerExe)) { Fail "Docker Desktop not found at $dockerExe" }
    Start-Process $dockerExe
    Write-Host "    Waiting for Docker to be ready (up to 60s)..." -ForegroundColor Yellow
    $deadline = (Get-Date).AddSeconds(60)
    do {
        Start-Sleep -Seconds 3
        docker info 2>$null | Out-Null
    } until ($LASTEXITCODE -eq 0 -or (Get-Date) -gt $deadline)
    if ($LASTEXITCODE -ne 0) { Fail "Docker did not start in time" }
}
Ok "Docker is running"

# ── 0a. MCP API key (the MCP server refuses to start without one) ───────────
$SECRETS_FILE = "$PSScriptRoot\deploy-secrets.ps1"
if (-not $env:MCP_API_KEY -and (Test-Path $SECRETS_FILE)) {
    . $SECRETS_FILE
    if ($MCP_API_KEY) { $env:MCP_API_KEY = $MCP_API_KEY }
}
if (-not $env:MCP_API_KEY -and $env:MCP_ALLOW_UNAUTHENTICATED -ne "true") {
    Write-Host "    WARN: MCP_API_KEY not set — the 'mcp' container will exit on startup." -ForegroundColor Yellow
    Write-Host "          Define `$MCP_API_KEY in deploy-secrets.ps1, or set `$env:MCP_ALLOW_UNAUTHENTICATED='true' for local dev." -ForegroundColor Yellow
}

# ── 1. Stop any running containers ──────────────────────────────────────────
Step "Stopping existing containers"
docker compose -f "$PSScriptRoot\docker-compose.yml" down
Ok "Existing containers stopped"

# ── 2. Build and start all services ─────────────────────────────────────────
Step "Building and starting all services (db, api, frontend)"
docker compose -f "$PSScriptRoot\docker-compose.yml" up --build -d
if ($LASTEXITCODE -ne 0) { Fail "docker compose up failed" }
Ok "All services started"

Write-Host "`nDeploy complete!" -ForegroundColor Green
Write-Host "  Frontend : http://localhost" -ForegroundColor White
Write-Host "  API      : http://localhost:5284" -ForegroundColor White
Write-Host "  DB       : localhost:1433 (sa / FlowBoard_Dev_123)" -ForegroundColor White
Write-Host "`nTo watch logs: docker compose logs -f" -ForegroundColor DarkGray
Write-Host "To stop:        docker compose down" -ForegroundColor DarkGray
