# FlowBoard — delete all Azure resources
# Usage: .\clean_azure.ps1
# Prerequisites: Azure CLI installed, az login done
#
# Deletes the entire resource group and everything inside it:
#   - Azure SQL Server + FlowBoardDb database
#   - Azure Container Registry (flowboardregistry)
#   - Container Apps Environment + all Container Apps (api, frontend, mcp)

. "$PSScriptRoot\deploy-vars.ps1"

function Step($msg) { Write-Host "`n==> $msg" -ForegroundColor Cyan }
function Ok($msg)   { Write-Host "    OK: $msg" -ForegroundColor Green }
function Fail($msg) { Write-Host "    FAIL: $msg" -ForegroundColor Red; exit 1 }

# ── 0. Check Azure CLI login ─────────────────────────────────────────────────
Step "Checking Azure CLI login"
az account show 2>$null | Out-Null
if ($LASTEXITCODE -ne 0) { Fail "Not logged in to Azure. Run: az login" }
$account = az account show --query "[name, id]" -o tsv
Ok "Logged in: $account"

# ── 1. Check resource group exists ──────────────────────────────────────────
Step "Checking resource group '$RG'"
$rgExists = az group exists --name $RG
if ($rgExists -ne "true") {
    Write-Host "    Resource group '$RG' does not exist — nothing to delete." -ForegroundColor Yellow
    exit 0
}
Ok "Resource group '$RG' found"

# ── 2. List what will be deleted ────────────────────────────────────────────
Step "Resources that will be deleted"
az resource list --resource-group $RG --query "[].{Name:name, Type:type}" -o table

# ── 3. Confirm ───────────────────────────────────────────────────────────────
Write-Host ""
Write-Host "  WARNING: This will permanently delete all resources in '$RG'." -ForegroundColor Red
Write-Host "  This cannot be undone." -ForegroundColor Red
Write-Host ""
$confirm = Read-Host "  Type the resource group name to confirm ('$RG')"
if ($confirm -ne $RG) {
    Write-Host "    Cancelled — name did not match." -ForegroundColor Yellow
    exit 0
}

# ── 4. Delete resource group ─────────────────────────────────────────────────
Step "Deleting resource group '$RG' (this may take a few minutes...)"
az group delete --name $RG --yes
if ($LASTEXITCODE -ne 0) { Fail "Failed to delete resource group" }
Ok "Resource group '$RG' deleted"

# ── 5. Verify ────────────────────────────────────────────────────────────────
Step "Verifying deletion"
$rgStillExists = az group exists --name $RG
if ($rgStillExists -eq "true") {
    Write-Host "    Resource group still exists (Azure may still be processing)" -ForegroundColor Yellow
} else {
    Ok "Confirmed — resource group '$RG' no longer exists"
}

Write-Host ""
Write-Host "Azure cleanup complete. No resources are running — no charges will accrue." -ForegroundColor Green
