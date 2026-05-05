Запусти локальную среду разработки FlowBoard через PowerShell-скрипт.

Выполни команду:
```
powershell -ExecutionPolicy Bypass -File "s:\FlowBoard\run_local.ps1"
```

Скрипт проверит prerequisites (.NET SDK, Node.js), восстановит пакеты, соберёт API и запустит API (http://localhost:5284) и фронтенд (http://localhost:5173) в отдельных окнах PowerShell.
