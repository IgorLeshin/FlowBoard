Задеплой FlowBoard в локальный Docker через PowerShell-скрипт.

Выполни команду:
```
powershell -ExecutionPolicy Bypass -File "s:\FlowBoard\deploy_docker.ps1"
```

Скрипт убедится что Docker Desktop запущен, остановит существующие контейнеры, пересоберёт и запустит все сервисы (db, api, frontend) в detached-режиме.

После успеха:
- Frontend: http://localhost
- API: http://localhost:5284
- DB: localhost:1433 (sa / FlowBoard_Dev_123)
