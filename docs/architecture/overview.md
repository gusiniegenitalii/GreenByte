# Архитектура (Спринт 1)

```
React + Phaser + Monaco ──POST /api/run──▶ Greenbyte.Api
                                             └─ Application.RunProgramService
                                                  ├─ Compiler (Roslyn + ApiGuard)  → сборка | диагностика
                                                  └─ Execution.ProcessCodeExecutor → процесс Greenbyte.Worker
                                                        └─ Sdk.Drone → GameEngine.Simulation → события
◀── events + final + evaluation ──
Phaser воспроизводит события по одному (чистый reducer applyEvent).
```

| Проект | Роль |
|---|---|
| Greenbyte.Domain | Сущности мира, DTO-контракты, JSON-настройки |
| Greenbyte.GameEngine | Детерминированная симуляция, уровни, оценка |
| Greenbyte.Sdk | Публичный API программы игрока (`Drone`) |
| Greenbyte.Compiler | Roslyn-компиляция, allowlist, запрет опасных API |
| Greenbyte.Execution | Запуск Worker-процесса с лимитами |
| Greenbyte.Worker | Загружает сборку игрока, связывает `Drone` с `Simulation` |
| Greenbyte.Application | Сценарий «скомпилировать и выполнить» |
| Greenbyte.Api | HTTP-слой, CORS, rate limit |

Решения:
- Симуляция живёт в Worker, поэтому `Drone.CanHarvest()` и `Drone.Energy` читают реальное состояние.
- Каждая команда (успешная или нет) = 1 тик. Нет времени/случайности → детерминизм.
- Запросы состояния (`CanHarvest`) пока бесплатны; платное `Scan()` (⚡1 по ТЗ) — позже.
- Контракты клиента: `packages/game-contracts` (должны совпадать с `Contracts.cs`).
