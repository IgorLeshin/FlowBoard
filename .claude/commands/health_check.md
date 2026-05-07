Run a post-deploy health check for FlowBoard in Azure Container Apps.

Execute the command:
```
powershell -ExecutionPolicy Bypass -File "s:\FlowBoard\health_check_azure.ps1"
```

The script checks:
1. Frontend availability (`GET /`)
2. API endpoint `GET /api/boards/1` — status 200 and presence of the `columns` field
3. SignalR handshake (`POST /hubs/board/negotiate`) — status 200 and presence of `connectionId`
4. Container replica status (api and frontend) via Azure CLI

Requires: `deploy-vars.ps1` (not in git) and an active `az login` session.

After execution, output a final report: a PASS/FAIL list for each check and the overall result.
If any checks fail, suggest possible causes and next steps.
