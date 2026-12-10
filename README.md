# GREENBYTE: Autonomous Farm

Образовательный симулятор фермы, где роботами управляют программы на **настоящем C#**.
Полное ТЗ — [`GREENBYTE_TZ.md`](docs/roadmap/GREENBYTE_TZ.md).

## Статус

Реализованы **Фазы 1–4** (ядро) и **Фаза 5** (обучающий режим); вертикальный срез
`C# → Roslyn → изолированный исполнитель → симуляция → Phaser`:

- поле 8×8, робот BYTE, 5 культур, почвы, вода/деревья/камни, удобрения, сканирование, энергия, инвентарь;
- производство: мельница → склад → заказы с наградой, зарядная станция ([docs/gameplay/economy.md](docs/gameplay/economy.md));
- **21 обучающая миссия** (команды → условия → циклы → данные → методы), последовательное открытие, звёзды,
  диалоги, подсказки, карточки «Новое», советы по коду, оценка с проверкой на скрытых полях ([docs/gameplay/missions.md](docs/gameplay/missions.md));
- редактор Monaco (C#, ошибки компиляции маркерами, автодополнение Drone API, черновик в localStorage);
- ASP.NET Core API: `GET /api/levels/{id}`, `POST /api/run`, `GET /api/health`;
- Roslyn-компиляция с allowlist ссылок и семантической проверкой запрещённых API;
- исполнение в отдельном процессе (`Greenbyte.Worker`): пустое окружение, лимит кучи, таймаут с Kill, лимит команд;
- детерминированная симуляция, оценка по ТЗ (без «универсальности»).

- PostgreSQL: схема из ТЗ (14 таблиц), SQL-миграции с раннером (`infrastructure/database`), Docker Compose;
- профиль игрока: гостевой аккаунт, опыт и уровни, 14 достижений, дерево технологий (15), библиотека программ,
  прогресс на сервере ([docs/gameplay/progression.md](docs/gameplay/progression.md));
- пошаговое выполнение («Пошагово» + «Шаг»), структурные логи (код игрока не логируется).

Не реализовано (следующие фазы): SignalR, PWA (manifest/service worker), миссии этапов 6–8, LSP-автодополнение,
E2E на Playwright, настоящий вход (пока гостевые аккаунты), эффекты технологий в свободном режиме. См. [docs/roadmap](docs/roadmap/status.md).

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
dotnet test apps/api/Greenbyte.slnx   # xUnit; для проверки хранилища на PostgreSQL задайте GREENBYTE_TEST_DB
                                      # (строка подключения к ПУСТОЙ БД), иначе эти тесты пропускаются
```

Фикстуры для тестов клиента пересоздаются командой
`dotnet run --project tools/FixtureGenerator -- apps/web/src/test-fixtures`.

## Структура

См. [docs/architecture/overview.md](docs/architecture/overview.md) и [security.md](docs/architecture/security.md).
