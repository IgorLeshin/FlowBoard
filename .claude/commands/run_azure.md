Задеплой FlowBoard в Azure Container Apps через PowerShell-скрипт.

Выполни команду:
```
powershell -ExecutionPolicy Bypass -File "s:\FlowBoard\deploy_azure.ps1"
```

Скрипт:
1. Проверит Docker Desktop
2. Залогинится в ACR
3. Соберёт и запушит образы API и фронтенда
4. Обновит Container Apps в Azure
5. Установит Anthropic API Key как секрет (если есть deploy-secrets.ps1)

Требует: `deploy-vars.ps1` (не в git) с переменными `$ACR_NAME`, `$ACR_SERVER`, `$RG`.
Опционально: `deploy-secrets.ps1` с `$ANTHROPIC_API_KEY`.
