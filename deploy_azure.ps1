# FlowBoard — build and deploy to Azure Container Apps
# Usage: .\deploy.ps1
# Prerequisites: Azure CLI installed, az login done

. "$PSScriptRoot\deploy-vars.ps1"

$SECRETS_FILE = "$PSScriptRoot\deploy-secrets.ps1"
if (Test-Path $SECRETS_FILE) {
    . $SECRETS_FILE
} else {
    Write-Host "WARN: deploy-secrets.ps1 not found — Anthropic key will not be updated" -ForegroundColor Yellow
}
if (-not $MCP_API_KEY) {
    Write-Host "WARN: `$MCP_API_KEY not set — on a fresh deploy the MCP container will refuse to start (fail-closed)" -ForegroundColor Yellow
}

$APP_API      = "api"
$APP_FRONTEND = "frontend"
$APP_MCP      = "mcp"
$TAG          = "latest"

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
        Start-Sleep -Seconds(3)
        docker info 2>$null | Out-Null
    } until ($LASTEXITCODE -eq 0 -or (Get-Date) -gt $deadline)
    if ($LASTEXITCODE -ne 0) { Fail "Docker did not start in time" }
}
Ok "Docker is running"

# ── 1. ACR login ────────────────────────────────────────────────────────────
Step "Logging in to ACR ($ACR_NAME)"
az acr login --name $ACR_NAME
if ($LASTEXITCODE -ne 0) { Fail "ACR login failed" }
Ok "ACR login successful"

# ── 2. Build API image ───────────────────────────────────────────────────────
Step "Building API image"
docker build `
    -t "$ACR_SERVER/${APP_API}:$TAG" `
    -f "./FlowBoardAPI/FlowBoardAPI/Dockerfile" `
    "./FlowBoardAPI"
if ($LASTEXITCODE -ne 0) { Fail "API build failed" }
Ok "API image built"

# ── 3. Push API image ────────────────────────────────────────────────────────
Step "Pushing API image to ACR"
docker push "$ACR_SERVER/${APP_API}:$TAG"
if ($LASTEXITCODE -ne 0) { Fail "API push failed" }
Ok "API image pushed"

# ── 4. Build frontend image ──────────────────────────────────────────────────
Step "Building frontend image"
docker build `
    -t "$ACR_SERVER/${APP_FRONTEND}:$TAG" `
    "./FlowBoardUI"
if ($LASTEXITCODE -ne 0) { Fail "Frontend build failed" }
Ok "Frontend image built"

# ── 5. Push frontend image ───────────────────────────────────────────────────
Step "Pushing frontend image to ACR"
docker push "$ACR_SERVER/${APP_FRONTEND}:$TAG"
if ($LASTEXITCODE -ne 0) { Fail "Frontend push failed" }
Ok "Frontend image pushed"

# ── 5b. Build MCP image ──────────────────────────────────────────────────────
Step "Building MCP image"
docker build `
    -t "$ACR_SERVER/${APP_MCP}:$TAG" `
    "./FlowBoardMCP"
if ($LASTEXITCODE -ne 0) { Fail "MCP build failed" }
Ok "MCP image built"

# ── 5c. Push MCP image ───────────────────────────────────────────────────────
Step "Pushing MCP image to ACR"
docker push "$ACR_SERVER/${APP_MCP}:$TAG"
if ($LASTEXITCODE -ne 0) { Fail "MCP push failed" }
Ok "MCP image pushed"

# ── 6. Deploy API Container App ──────────────────────────────────────────────
Step "Deploying API to Container App '$APP_API'"
# --max-replicas 1: the AI rate-limit counters live in memory per replica, so scaling out would multiply
# the limits. The daily token budget is in SQL and holds either way.
az containerapp update `
    --name $APP_API `
    --resource-group $RG `
    --image "$ACR_SERVER/${APP_API}:$TAG" `
    --max-replicas 1
if ($LASTEXITCODE -ne 0) { Fail "API deploy failed" }
Ok "API deployed"

# ── 6a. Set Anthropic API key as Container App secret ───────────────────────
if ($ANTHROPIC_API_KEY) {
    Step "Setting Anthropic API key secret"
    az containerapp secret set `
        --name $APP_API `
        --resource-group $RG `
        --secrets "anthropic-api-key=$ANTHROPIC_API_KEY"
    az containerapp update `
        --name $APP_API `
        --resource-group $RG `
        --set-env-vars "Anthropic__ApiKey=secretref:anthropic-api-key"
    if ($LASTEXITCODE -ne 0) { Fail "Failed to set Anthropic secret" }
    Ok "Anthropic API key set"
}

# ── 6b. Restart API to force fresh image pull ────────────────────────────────
Step "Restarting API container"
$apiRevision = az containerapp show --name $APP_API --resource-group $RG --query "properties.latestRevisionName" -o tsv
az containerapp revision restart --name $APP_API --resource-group $RG --revision $apiRevision
if ($LASTEXITCODE -ne 0) { Fail "API restart failed" }
Ok "API restarted"

# ── 7. Deploy frontend Container App ────────────────────────────────────────
Step "Deploying frontend to Container App '$APP_FRONTEND'"
az containerapp update `
    --name $APP_FRONTEND `
    --resource-group $RG `
    --image "$ACR_SERVER/${APP_FRONTEND}:$TAG"
if ($LASTEXITCODE -ne 0) { Fail "Frontend deploy failed" }
Ok "Frontend deployed"

# ── 7a. Restart frontend to force fresh image pull ───────────────────────────
Step "Restarting frontend container"
$frontendRevision = az containerapp show --name $APP_FRONTEND --resource-group $RG --query "properties.latestRevisionName" -o tsv
az containerapp revision restart --name $APP_FRONTEND --resource-group $RG --revision $frontendRevision
if ($LASTEXITCODE -ne 0) { Fail "Frontend restart failed" }
Ok "Frontend restarted"

# ── 8. Deploy MCP Container App (create on first run, update on subsequent) ──
Step "Deploying MCP to Container App '$APP_MCP'"
$mcpExists = az containerapp show --name $APP_MCP --resource-group $RG --query "name" -o tsv 2>$null
if ($mcpExists) {
    az containerapp update `
        --name $APP_MCP `
        --resource-group $RG `
        --image "$ACR_SERVER/${APP_MCP}:$TAG"
} else {
    az containerapp create `
        --name $APP_MCP `
        --resource-group $RG `
        --environment $APPS_ENV `
        --image "$ACR_SERVER/${APP_MCP}:$TAG" `
        --registry-server $ACR_SERVER `
        --ingress external `
        --target-port 3000 `
        --env-vars "PORT=3000"
}
if ($LASTEXITCODE -ne 0) { Fail "MCP deploy failed" }
Ok "MCP deployed"

# ── 8a. Set MCP API key as Container App secret ───────────────────────────────
if ($MCP_API_KEY) {
    Step "Setting MCP API key secret"
    $apiFqdn = az containerapp show --name $APP_API --resource-group $RG --query "properties.configuration.ingress.fqdn" -o tsv
    az containerapp secret set `
        --name $APP_MCP `
        --resource-group $RG `
        --secrets "mcp-api-key=$MCP_API_KEY"
    az containerapp update `
        --name $APP_MCP `
        --resource-group $RG `
        --set-env-vars "MCP_API_KEY=secretref:mcp-api-key" "FLOWBOARD_API_URL=https://$apiFqdn"
    if ($LASTEXITCODE -ne 0) { Fail "Failed to set MCP secrets" }
    Ok "MCP API key set"
}

# ── 8b. Restart MCP to force fresh image pull ─────────────────────────────────
Step "Restarting MCP container"
$mcpRevision = az containerapp show --name $APP_MCP --resource-group $RG --query "properties.latestRevisionName" -o tsv
az containerapp revision restart --name $APP_MCP --resource-group $RG --revision $mcpRevision
if ($LASTEXITCODE -ne 0) { Fail "MCP restart failed" }
Ok "MCP restarted"

Write-Host "`nDeploy complete!" -ForegroundColor Green
