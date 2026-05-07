Deploy FlowBoard to local Docker via PowerShell script.

Execute the command:
```
powershell -ExecutionPolicy Bypass -File "s:\FlowBoard\deploy_docker.ps1"
```

The script will verify Docker Desktop is running, stop any existing containers, rebuild and start all services (db, api, frontend) in detached mode.

On success:
- Frontend: http://localhost
- API: http://localhost:5284
- DB: localhost:1433 (sa / FlowBoard_Dev_123)
