-- GREENBYTE: начальная схема (ТЗ, раздел 11). Идентификаторы контента (миссии, технологии, достижения)
-- — строковые slug'и из игровых данных (например 'mission-001'), а не сгенерированные uuid.

CREATE TABLE users (
    id          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    username    text NOT NULL UNIQUE CHECK (length(username) BETWEEN 3 AND 32),
    created_at  timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE player_profiles (
    user_id       uuid PRIMARY KEY REFERENCES users(id) ON DELETE CASCADE,
    display_name  text NOT NULL,
    player_level  int  NOT NULL DEFAULT 1 CHECK (player_level >= 1),
    experience    int  NOT NULL DEFAULT 0 CHECK (experience >= 0),
    updated_at    timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE worlds (
    id           text PRIMARY KEY,               -- 'green-01'
    title        text NOT NULL,
    width        int  NOT NULL CHECK (width > 0),
    height       int  NOT NULL CHECK (height > 0)
);

-- Первая версия: одно основное сохранение на игрока + версия формата (ТЗ, п. 11).
CREATE TABLE game_saves (
    user_id         uuid PRIMARY KEY REFERENCES users(id) ON DELETE CASCADE,
    world_id        text NOT NULL REFERENCES worlds(id),
    format_version  int  NOT NULL,
    data            jsonb NOT NULL,
    updated_at      timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE missions (
    id           text PRIMARY KEY,               -- 'mission-001'
    sort_order   int  NOT NULL UNIQUE,
    title        text NOT NULL,
    stage        int  NOT NULL CHECK (stage BETWEEN 1 AND 8)   -- этап образовательной программы
);

CREATE TABLE mission_progress (
    user_id       uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    mission_id    text NOT NULL REFERENCES missions(id),
    completed     boolean NOT NULL DEFAULT false,
    best_score    int NOT NULL DEFAULT 0 CHECK (best_score >= 0),
    attempts      int NOT NULL DEFAULT 0 CHECK (attempts >= 0),
    completed_at  timestamptz,
    PRIMARY KEY (user_id, mission_id)
);

CREATE TABLE programs (
    id          uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id     uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    name        text NOT NULL CHECK (length(name) BETWEEN 1 AND 100),
    source      text NOT NULL CHECK (length(source) <= 20000),
    created_at  timestamptz NOT NULL DEFAULT now(),
    updated_at  timestamptz NOT NULL DEFAULT now(),
    UNIQUE (user_id, name)
);

CREATE TABLE program_runs (
    id            uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id       uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    program_id    uuid REFERENCES programs(id) ON DELETE SET NULL,
    mission_id    text REFERENCES missions(id),
    status        text NOT NULL,                 -- completed | compile_error | timeout | ...
    commands      int  NOT NULL DEFAULT 0,
    energy_spent  int  NOT NULL DEFAULT 0,
    score         int,
    created_at    timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX ix_program_runs_user_created ON program_runs (user_id, created_at DESC);

CREATE TABLE achievements (
    id           text PRIMARY KEY,               -- 'first-harvest'
    title        text NOT NULL,
    description  text NOT NULL
);

CREATE TABLE player_achievements (
    user_id         uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    achievement_id  text NOT NULL REFERENCES achievements(id),
    earned_at       timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (user_id, achievement_id)
);

CREATE TABLE technologies (
    id        text PRIMARY KEY,                  -- 'agro-fertilizer-1'
    branch    text NOT NULL CHECK (branch IN ('agriculture','robotics','programming','automation','energy')),
    title     text NOT NULL,
    cost      int  NOT NULL DEFAULT 0 CHECK (cost >= 0)
);

CREATE TABLE unlocked_technologies (
    user_id        uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    technology_id  text NOT NULL REFERENCES technologies(id),
    unlocked_at    timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (user_id, technology_id)
);

CREATE TABLE inventory (
    user_id   uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    item      text NOT NULL,                     -- 'Wheat', 'Seeds', 'Flour'
    quantity  int  NOT NULL DEFAULT 0 CHECK (quantity >= 0),
    PRIMARY KEY (user_id, item)
);

CREATE TABLE learning_progress (
    user_id     uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    topic       text NOT NULL,                   -- 'conditions', 'loops', ...
    mastered    boolean NOT NULL DEFAULT false,
    updated_at  timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (user_id, topic)
);

INSERT INTO worlds (id, title, width, height) VALUES ('green-01', 'Станция GREEN-01', 8, 8);
INSERT INTO missions (id, sort_order, title, stage) VALUES ('level-01', 1, 'Первый урожай', 1);
