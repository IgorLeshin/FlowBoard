# FlowBoard — post-deploy health check for Azure Container Apps
# Usage: .\health_check_azure.ps1

. "$PSScriptRoot\deploy-vars.ps1"

$APP_API      = "api"
$APP_FRONTEND = "frontend"
$PASSED       = 0
$FAILED       = 0

function Step($msg) { Write-Host "`n==> $msg" -ForegroundColor Cyan }
function Pass($msg) { Write-Host "    PASS: $msg" -ForegroundColor Green; $script:PASSED++ }
function Fail($msg) { Write-Host "    FAIL: $msg" -ForegroundColor Red;  $script:FAILED++ }
function Info($msg) { Write-Host "    INFO: $msg" -ForegroundColor Gray }

# ── 0. Resolve Container App URLs via Azure CLI ──────────────────────────────
Step "Resolving Container App URLs"

$API_FQDN = az containerapp show `
    --name $APP_API `
    --resource-group $RG `
    --query "properties.configuration.ingress.fqdn" `
    --output tsv 2>$null
if (-not $API_FQDN) {
    Write-Host "FAIL: Cannot resolve API app URL — is the app deployed and az login active?" -ForegroundColor Red
    exit 1
}

$FE_FQDN = az containerapp show `
    --name $APP_FRONTEND `
    --resource-group $RG `
    --query "properties.configuration.ingress.fqdn" `
    --output tsv 2>$null
if (-not $FE_FQDN) {
    Write-Host "FAIL: Cannot resolve frontend app URL" -ForegroundColor Red
    exit 1
}

$API_URL = "https://$API_FQDN"
$FE_URL  = "https://$FE_FQDN"
Info "API:      $API_URL"
Info "Frontend: $FE_URL"

# ── Helper: HTTP GET check ───────────────────────────────────────────────────
function Check-Get {
    param(
        [string]$Label,
        [string]$Url,
        [int]   $ExpectedStatus = 200,
        [string]$BodyContains   = ""
    )
    try {
        $resp = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 15 -ErrorAction Stop
        if ($resp.StatusCode -ne $ExpectedStatus) {
            Fail "$Label — expected HTTP $ExpectedStatus, got $($resp.StatusCode)"
            return
        }
        if ($BodyContains -and $resp.Content -notmatch [regex]::Escape($BodyContains)) {
            Fail "$Label — HTTP $($resp.StatusCode) but body missing '$BodyContains'"
            return
        }
        Pass "$Label — HTTP $($resp.StatusCode)"
    } catch {
        Fail "$Label — $($_.Exception.Message)"
    }
}

# ── 1. Frontend ──────────────────────────────────────────────────────────────
Step "Frontend"
Check-Get "GET /"  "$FE_URL/"

# ── 2. API ───────────────────────────────────────────────────────────────────
Step "API"
Check-Get "GET /api/boards/1"  "$API_URL/api/boards/1"  200  '"id":1'
Check-Get "GET /api/boards/1 has columns"  "$API_URL/api/boards/1"  200  '"columns":'

# ── 3. SignalR negotiate ─────────────────────────────────────────────────────
Step "SignalR"
try {
    $neg = Invoke-WebRequest `
        -Uri    "$API_URL/hubs/board/negotiate?negotiateVersion=1" `
        -Method Post `
        -UseBasicParsing `
        -TimeoutSec 15 `
        -ErrorAction Stop
    if ($neg.StatusCode -eq 200 -and $neg.Content -match "connectionId") {
        Pass "POST /hubs/board/negotiate — HTTP 200, connectionId present"
    } else {
        $preview = $neg.Content.Substring(0, [Math]::Min(200, $neg.Content.Length))
        Fail "POST /hubs/board/negotiate — unexpected response: $preview"
    }
} catch {
    Fail "POST /hubs/board/negotiate — $($_.Exception.Message)"
}

# ── 4. Container replica status ──────────────────────────────────────────────
Step "Container replicas"
foreach ($app in @($APP_API, $APP_FRONTEND)) {
    try {
        $replicas = az containerapp replica list `
            --name $app `
            --resource-group $RG `
            --query "[].{name:name,state:properties.runningState}" `
            --output json 2>$null | ConvertFrom-Json
        if (-not $replicas -or $replicas.Count -eq 0) {
            Fail "$app — no replica data returned"
        } else {
            $running = @($replicas | Where-Object { $_.state -eq "Running" })
            if ($running.Count -gt 0) {
                Pass "$app — $($running.Count) replica(s) Running"
            } else {
                $states = ($replicas | ForEach-Object { $_.state }) -join ", "
                Fail "$app — no running replicas (states: $states)"
            }
        }
    } catch {
        Fail "$app replicas — $($_.Exception.Message)"
    }
}

# ── Summary ──────────────────────────────────────────────────────────────────
$total = $PASSED + $FAILED
Write-Host "`n$('─' * 50)" -ForegroundColor Gray
if ($FAILED -eq 0) {
    Write-Host "  All $total checks passed" -ForegroundColor Green
} else {
    Write-Host "  $PASSED/$total passed   |   $FAILED FAILED" -ForegroundColor $(if ($FAILED -gt 0) { "Red" } else { "Green" })
}
Write-Host "$('─' * 50)`n" -ForegroundColor Gray

if ($FAILED -gt 0) { exit 1 }
