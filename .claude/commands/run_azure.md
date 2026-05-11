Deploy FlowBoard to Azure Container Apps via PowerShell script.

Execute the command using the PowerShell tool (not Bash) so the working directory is correct for Docker context paths:
```
Set-Location "s:\FlowBoard"; pwsh -ExecutionPolicy Bypass -File "s:\FlowBoard\deploy_azure.ps1"
```

The script will:
1. Verify Docker Desktop is running
2. Log in to ACR
3. Build and push API and frontend images
4. Update Container Apps in Azure
5. Set the Anthropic API Key as a secret (if deploy-secrets.ps1 is present)

Requires: `deploy-vars.ps1` (not in git) with variables `$ACR_NAME`, `$ACR_SERVER`, `$RG`.
Optional: `deploy-secrets.ps1` with `$ANTHROPIC_API_KEY`.
