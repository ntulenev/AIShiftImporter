# AIShiftImporter

Демонстрация импорта смен на ASP.NET Core 10 по статье [Как встроить LLM в сервис на C#](https://ntulenev.com/public-notes/csharp-and-llm-ru).

Сборка проекта и проверка правил C# из SimpleAgent

```powershell
dotnet build src/AIShiftImporter.slnx
pwsh src/build/verify-rules.ps1
```

## Локальный запуск

```powershell
docker compose up -d --wait
dotnet run --project src/AIShiftImporter
```

Отправьте `samples/shifts.csv` как поле `file` в `POST http://localhost:5176/api/imports`.
Запрос `GET /api/imports/{id}` возвращает статус и журнал. В `samples/unknown.csv` есть неизвестный E999.
Весь файл останется на проверке до решения оператора.
