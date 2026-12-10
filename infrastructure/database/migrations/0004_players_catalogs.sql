-- Фаза 5 (часть 2): гостевая идентификация, каталог достижений и дерево технологий.
-- Каталоги — из кода (Greenbyte.Application/Players); тесты PlayerCatalogTests следят за совпадением.

-- Гостевой аккаунт: секретный токен выдаётся клиенту один раз, в БД хранится только его SHA-256.
ALTER TABLE users ADD COLUMN token_hash text UNIQUE;

INSERT INTO achievements (id, title, description) VALUES
    ('first-mission', 'Первые шаги', 'Выполни первую миссию.'),
    ('stage-1-complete', 'Станция проснулась', 'Пройди все миссии этапа «Первые команды».'),
    ('stage-2-complete', 'Мастер условий', 'Пройди все миссии этапа «Условия».'),
    ('stage-3-complete', 'Покоритель циклов', 'Пройди все миссии этапа «Циклы».'),
    ('stage-4-complete', 'Хозяин данных', 'Пройди все миссии этапа «Данные».'),
    ('stage-5-complete', 'Архитектор методов', 'Пройди все миссии этапа «Методы».'),
    ('perfect', 'Безупречно', 'Набери 100 баллов в любой миссии.'),
    ('three-stars-5', 'Звёздный огород', 'Получи три звезды в пяти миссиях.'),
    ('oops', 'Ой, росток!', 'Случайно вырви росток командой Harvest().'),
    ('bugfixer', 'Охотник за багами', 'Исправь ошибки в миссии «Найди ошибку».'),
    ('farm-to-table', 'От поля до заказа', 'Выполни свой первый заказ.'),
    ('universal', 'Универсал', 'Пройди миссию как минимум с тремя скрытыми полями — на всех.'),
    ('persistent', 'Упорство', 'Запусти одну миссию 10 раз.'),
    ('all-missions', 'Хозяин GREEN-01', 'Выполни все миссии.')
ON CONFLICT (id) DO UPDATE SET title = EXCLUDED.title, description = EXCLUDED.description;

INSERT INTO technologies (id, branch, title, cost) VALUES
    ('agro-carrot', 'agriculture', 'Морковь', 1),
    ('agro-potato', 'agriculture', 'Картофель', 1),
    ('agro-corn', 'agriculture', 'Кукуруза и тыква', 2),
    ('rob-scanner', 'robotics', 'Сканер', 1),
    ('rob-fertilizer', 'robotics', 'Распылитель', 1),
    ('rob-chassis', 'robotics', 'Усиленное шасси', 2),
    ('prog-conditions', 'programming', 'Условия', 1),
    ('prog-loops', 'programming', 'Циклы', 1),
    ('prog-methods', 'programming', 'Методы', 2),
    ('auto-mill', 'automation', 'Мельница', 1),
    ('auto-warehouse', 'automation', 'Склад', 1),
    ('auto-orders', 'automation', 'Заказы', 2),
    ('energy-battery-1', 'energy', 'Аккумулятор I', 1),
    ('energy-battery-2', 'energy', 'Аккумулятор II', 1),
    ('energy-charger', 'energy', 'Зарядная станция', 2)
ON CONFLICT (id) DO UPDATE SET branch = EXCLUDED.branch, title = EXCLUDED.title, cost = EXCLUDED.cost;
