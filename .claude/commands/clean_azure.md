Delete all FlowBoard Azure resources to stop credit charges.

Execute the command using the PowerShell tool:
```
Set-Location "s:\FlowBoard"; pwsh -ExecutionPolicy Bypass -File "s:\FlowBoard\clean_azure.ps1"
```

The script will:
1. Verify Azure CLI login (`az login` if needed)
2. Check that resource group `flowboard-rg` exists
3. List all resources that will be deleted
4. Ask for confirmation (must type the resource group name)
5. Delete the entire resource group and everything inside it:
   - Azure SQL Server + FlowBoardDb database
   - Azure Container Registry (flowboardregistry)
   - Container Apps Environment + all Container Apps (api, frontend, mcp)
6. Verify deletion

Requires: `deploy-vars.ps1` (not in git) for the `$RG` variable.
This action is irreversible — all data in Azure SQL will be permanently lost.
