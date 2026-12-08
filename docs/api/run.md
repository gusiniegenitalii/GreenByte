# API

`GET /api/levels/{id}` → `LevelInfo` (описание, стартовый код, начальный снимок мира).

`POST /api/run` `{ "levelId": "level-01", "code": "..." }` → `RunResponse`.
`status`: `compile_error | completed | runtime_error | command_limit | timeout | worker_error`.
Лимиты: тело ≤ 64 КБ, код ≤ 20 000 символов, 30 запусков/мин с IP.
