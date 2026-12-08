# GREENBYTE: Autonomous Farm

Образовательный симулятор фермы, где роботами управляют программы на **настоящем C#**.
Полное ТЗ — [`GREENBYTE_TZ.md`](docs/roadmap/GREENBYTE_TZ.md).

## Статус

Реализованы **Фазы 1–3** и ядро **Фазы 4**; вертикальный срез
`C# → Roslyn → изолированный исполнитель → симуляция → Phaser`:

- поле 8×8, робот BYTE, 5 культур, почвы, вода/деревья/камни, удобрения, сканирование, энергия, инвентарь;
- производство: мельница → склад → заказы с наградой, зарядная станция; 2 миссии ([docs/gameplay/economy.md](docs/gameplay/economy.md));
- редактор Monaco (C#, ошибки компиляции маркерами, автодополнение Drone API, черновик в localStorage);
- ASP.NET Core API: `GET /api/levels/{id}`, `POST /api/run`, `GET /api/health`;
- Roslyn-компиляция с allowlist ссылок и семантической проверкой запрещённых API;
- исполнение в отдельном процессе (`Greenbyte.Worker`): пустое окружение, лимит кучи, таймаут с Kill, лимит команд;
- детерминированная симуляция, оценка по ТЗ (без «универсальности»).

- PostgreSQL: схема из ТЗ (14 таблиц), SQL-миграции с раннером (`infrastructure/database`), Docker Compose;
- пошаговое выполнение («Пошагово» + «Шаг»), структурные логи (код игрока не логируется).

Не реализовано (следующие фазы): SignalR, PWA (manifest/service worker), остальные миссии, LSP-автодополнение,
E2E на Playwright, репозитории и сохранения в БД. См. [docs/roadmap](docs/roadmap/status.md).

## Запуск

Требования: Node 22+, .NET SDK 10.

```bash
npm install
dotnet run --project apps/api/Greenbyte.Api     # API на :5080 (без БД; для БД: ConnectionStrings__Postgres=...)
npm run dev                                     # web на :5173 (проксирует /api)
```

Без .NET (только интерфейс, **не настоящий C#**): `npm run dev:mock`.

Весь стек в Docker: `cp .env.example .env`, задайте пароль, затем `docker compose up --build` → http://localhost:8080.

## Тесты

```bash
npm test                              # vitest (web; reducer сверяется с фикстурами РЕАЛЬНОГО API)
dotnet test apps/api/Greenbyte.slnx   # xUnit (симуляция, компилятор)
```

Фикстуры для тестов клиента пересоздаются командой
`dotnet run --project tools/FixtureGenerator -- apps/web/src/test-fixtures`.

## Структура

См. [docs/architecture/overview.md](docs/architecture/overview.md) и [security.md](docs/architecture/security.md).
