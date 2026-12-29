# GREENBYTE: Autonomous Farm

Образовательный симулятор фермы, где роботами управляют программы на **настоящем C#**.
Полное ТЗ — [`GREENBYTE_TZ.md`](docs/roadmap/GREENBYTE_TZ.md).

## Статус

Реализованы **Фазы 1–6**: фундамент, прототип, исполнение C#, игровой мир, обучающий режим, интерфейс и PWA; вертикальный срез
`C# → Roslyn → изолированный исполнитель → симуляция → Phaser`:

- поле 8×8, робот BYTE, 5 культур, почвы, вода/деревья/камни, удобрения, сканирование, энергия, инвентарь;
- производство: мельница → склад → заказы с наградой, зарядная станция ([docs/gameplay/economy.md](docs/gameplay/economy.md));
- **23 обучающие миссии** (команды → условия → циклы → данные → методы), последовательное открытие, звёзды,
  диалоги, подсказки, карточки «Новое», советы по коду, оценка с проверкой на скрытых полях ([docs/gameplay/missions.md](docs/gameplay/missions.md));
- редактор Monaco (C#, ошибки компиляции маркерами, автодополнение Drone API, черновик в localStorage);
- ASP.NET Core API: `GET /api/levels/{id}`, `POST /api/run`, `GET /api/health`;
- Roslyn-компиляция с allowlist ссылок и семантической проверкой запрещённых API;
- исполнение в отдельном процессе (`Greenbyte.Worker`): пустое окружение, лимит кучи, таймаут с Kill, лимит команд;
- детерминированная симуляция, оценка по ТЗ (без «универсальности»).

- PostgreSQL: схема из ТЗ (14 таблиц), SQL-миграции с раннером (`infrastructure/database`), Docker Compose;
- **языковой сервер на Roslyn** (отдельный проект, JSON-RPC в формате LSP): автодополнение, hover, подсказки сигнатур и живая
  диагностика только по разрешённому API ([docs/architecture/language-server.md](docs/architecture/language-server.md));
- **PWA**: устанавливается как приложение, открывается без сети, хранит черновики; адаптивная раскладка для телефона
  с вкладками ([docs/architecture/pwa.md](docs/architecture/pwa.md));
- профиль игрока: гостевой аккаунт, опыт и уровни, 14 достижений, дерево технологий (15), библиотека программ,
  прогресс на сервере ([docs/gameplay/progression.md](docs/gameplay/progression.md));
- пошаговое выполнение («Пошагово» + «Шаг»), структурные логи (код игрока не логируется).

Не реализовано (следующие фазы): SignalR, миссии этапов 6–8, настоящий вход (пока гостевые аккаунты), эффекты технологий
в свободном режиме, проверка на реальных устройствах. См. [docs/roadmap](docs/roadmap/status.md).

## Запуск

Требования: Node 22+, .NET SDK 10.

```bash
npm install
dotnet run --project apps/api/Greenbyte.Api     # API на :5080 (без БД; для БД: ConnectionStrings__Postgres=...)
npm run dev                                     # web на :5173 (проксирует /api)
```

Без .NET (только интерфейс, **не настоящий C#**): `npm run dev:mock`.

Весь стек в Docker: `cp .env.example .env`, задайте пароль, затем `docker compose up --build` → http://localhost:8080.

## Запуск с телефона (iPhone / Android)

Приложение не запускается «на самом телефоне»: его нужно запустить на компьютере (или сервере), а телефон открывает его как сайт.
Нужны **.NET SDK 10**, **Node 22+**.

**1. Быстро, в одной Wi-Fi сети (без установки как приложения).**

```bash
npm install
dotnet run --project apps/api/Greenbyte.Api            # терминал 1: API на :5080
npm run dev -w @greenbyte/web -- --host                # терминал 2: клиент; Vite покажет «Network: http://192.168.x.x:5173»
```

Открой этот адрес в Safari на телефоне. Игра работает, но по `http://` Service Worker не включится: без HTTPS нет ни офлайна, ни установки.

**2. С установкой как приложения (PWA): HTTPS-туннель.**

```bash
npm install && npm run build
dotnet run --project apps/api/Greenbyte.Api            # терминал 1
npm run preview -w @greenbyte/web -- --host            # терминал 2: собранный клиент на :4173 (проксирует /api)
cloudflared tunnel --url http://localhost:4173         # терминал 3: напечатает https://что-то.trycloudflare.com
```

Открой выданный `https://…` в **Safari** → «Поделиться» → **«На экран „Домой“»**. (В iOS нет кнопки «Установить» и события
установки — только это меню.) Адреса `*.trycloudflare.com`, `*.ngrok-free.app`, `*.ngrok.app`, `*.loca.lt` уже разрешены в `vite.config.ts`.

**iOS: профиль гостя в Safari и в иконке на экране — разные хранилища.** Сначала добавь на экран «Домой», потом играй уже оттуда,
иначе прогресс из Safari в приложение не перенесётся.

**3. Постоянно:** сервер (VPS) с `docker compose up --build` за обратным прокси с HTTPS (Caddy/nginx + домен).

## Тесты

```bash
npm test                              # vitest (web; reducer сверяется с фикстурами РЕАЛЬНОГО API)
npm run e2e                           # 22 сквозных шага в настоящем браузере (нужны запущенные API и клиент,
                                      # BASE_URL и CHROME_PATH; см. apps/web/e2e/e2e.mjs)
dotnet test apps/api/Greenbyte.slnx   # xUnit; для проверки хранилища на PostgreSQL задайте GREENBYTE_TEST_DB
                                      # (строка подключения к ПУСТОЙ БД), иначе эти тесты пропускаются
```

Фикстуры для тестов клиента пересоздаются командой
`dotnet run --project tools/FixtureGenerator -- apps/web/src/test-fixtures`.

## Структура

См. [docs/architecture/overview.md](docs/architecture/overview.md) и [security.md](docs/architecture/security.md).
