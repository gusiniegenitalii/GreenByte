# GREENBYTE: Autonomous Farm

Образовательный симулятор фермы, где роботами управляют программы на **настоящем C#**.
Полное ТЗ — [`GREENBYTE_TZ.md`](docs/roadmap/GREENBYTE_TZ.md).

## Статус

Реализованы **Фаза 1 (фундамент)** и **Спринт 1 «Первый робот»** — вертикальный срез
`C# → Roslyn → изолированный исполнитель → симуляция → Phaser`:

- поле 8×8, робот BYTE, растения, энергия, инвентарь, одна миссия;
- редактор Monaco (C#, ошибки компиляции маркерами, автодополнение Drone API, черновик в localStorage);
- ASP.NET Core API: `GET /api/levels/{id}`, `POST /api/run`, `GET /api/health`;
- Roslyn-компиляция с allowlist ссылок и семантической проверкой запрещённых API;
- исполнение в отдельном процессе (`Greenbyte.Worker`): пустое окружение, лимит кучи, таймаут с Kill, лимит команд;
- детерминированная симуляция, оценка по ТЗ (без «универсальности»).

Не реализовано (следующие фазы): PostgreSQL и миграции, SignalR, PWA (manifest/service worker),
циклы/классы в обучении, остальные миссии, LSP-автодополнение, E2E-тесты. См. [docs/roadmap](docs/roadmap/status.md).

## Запуск

Требования: Node 22+, .NET SDK 10.

```bash
npm install
dotnet run --project apps/api/Greenbyte.Api     # API на :5080
npm run dev                                     # web на :5173 (проксирует /api)
```

Без .NET (только интерфейс, **не настоящий C#**): `npm run dev:mock`.

Весь стек в Docker: `docker compose up --build` → http://localhost:8080.

## Тесты

```bash
npm test                              # vitest (web)
dotnet test apps/api/Greenbyte.slnx   # xUnit (симуляция, компилятор)
```

## Структура

См. [docs/architecture/overview.md](docs/architecture/overview.md) и [security.md](docs/architecture/security.md).
