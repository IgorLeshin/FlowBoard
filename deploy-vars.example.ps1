# Azure deployment variables — sourced by deploy_azure.ps1, health_check_azure.ps1, clean_azure.ps1.
# Copy to deploy-vars.ps1 and fill in real values. deploy-vars.ps1 is git-ignored — never commit it.

# Optional: add the Azure CLI to PATH if it is not on it already
# $env:PATH += ";C:\Program Files\Microsoft SDKs\Azure\CLI2\wbin"

$RG         = "<resource-group>"
$LOCATION   = "<azure-region>"
$ACR_NAME   = "<acr-name>"
$ACR_SERVER = "<acr-name>.azurecr.io"
$APPS_ENV   = "<container-apps-environment>"
