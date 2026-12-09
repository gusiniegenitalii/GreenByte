-- Фаза 5: каталог из 21 миссии. Порядок прохождения = sort_order; этап = stage (ТЗ, раздел 3).
-- Источник правды — код (Greenbyte.GameEngine/Missions.cs); тест MissionCatalogTests следит, чтобы они совпадали.

-- Сдвигаем старые номера, чтобы не нарушить UNIQUE(sort_order) при переупорядочивании.
UPDATE missions SET sort_order = sort_order + 1000;

INSERT INTO missions (id, sort_order, title, stage) VALUES
    ('level-01', 1, 'Первый урожай', 1),
    ('level-03', 2, 'Поворот', 1),
    ('level-04', 3, 'Посадка и полив', 1),
    ('level-05', 4, 'Маленький огород', 1),
    ('level-06', 5, 'Найди ошибку', 1),
    ('level-07', 6, 'Только спелые', 2),
    ('level-08', 7, 'Если… иначе', 2),
    ('level-09', 8, 'Нужная культура', 2),
    ('level-10', 9, 'Низкий заряд', 2),
    ('level-11', 10, 'Цикл for', 3),
    ('level-12', 11, 'Цикл while', 3),
    ('level-13', 12, 'Засеять ряд', 3),
    ('level-14', 13, 'Вложенные циклы', 3),
    ('level-02', 14, 'Первый заказ', 3),
    ('level-16', 15, 'Переменные', 4),
    ('level-17', 16, 'Строки и культуры', 4),
    ('level-18', 17, 'Массив семян', 4),
    ('level-19', 18, 'План посадки', 4),
    ('level-20', 19, 'Свой метод', 5),
    ('level-21', 20, 'Метод с возвратом', 5),
    ('level-22', 21, 'Метод с параметрами', 5)
ON CONFLICT (id) DO UPDATE
    SET sort_order = EXCLUDED.sort_order, title = EXCLUDED.title, stage = EXCLUDED.stage;
