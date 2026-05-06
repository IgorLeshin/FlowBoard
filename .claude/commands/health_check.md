Запусти post-deploy health check для FlowBoard в Azure Container Apps.

Выполни команду:
```
powershell -ExecutionPolicy Bypass -File "s:\FlowBoard\health_check_azure.ps1"
```

Скрипт проверяет:
1. Доступность фронтенда (`GET /`)
2. API endpoint `GET /api/boards/1` — статус 200 и наличие поля `columns`
3. SignalR handshake (`POST /hubs/board/negotiate`) — статус 200 и наличие `connectionId`
4. Статус реплик контейнеров (api и frontend) через Azure CLI

Требует: `deploy-vars.ps1` (не в git) и активную сессию `az login`.

После выполнения выведи итоговый отчёт: список PASS/FAIL по каждой проверке и общий результат.
Если есть упавшие проверки — предложи возможные причины и следующие шаги.
