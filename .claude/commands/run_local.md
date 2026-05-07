Start the FlowBoard local development environment via PowerShell script.

Execute the command:
```
powershell -ExecutionPolicy Bypass -File "s:\FlowBoard\run_local.ps1"
```

The script will check prerequisites (.NET SDK, Node.js), restore packages, build the API, and start the API (http://localhost:5284) and frontend (http://localhost:5173) in separate PowerShell windows.
