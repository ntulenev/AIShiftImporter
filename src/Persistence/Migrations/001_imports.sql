CREATE TABLE IF NOT EXISTS employees (
    id text PRIMARY KEY,
    name text NOT NULL,
    team text NOT NULL
);

CREATE TABLE IF NOT EXISTS imports (
    id uuid PRIMARY KEY,
    name text NOT NULL,
    content bytea NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    stage text NOT NULL DEFAULT 'Processing',
    lease_until timestamptz,
    attempt int NOT NULL DEFAULT 0,
    method text NOT NULL DEFAULT '',
    shift_count int NOT NULL DEFAULT 0,
    issue text,
    drafts jsonb NOT NULL DEFAULT '[]',
    trace jsonb NOT NULL DEFAULT '[]'
);
CREATE INDEX IF NOT EXISTS imports_order ON imports (created_at DESC, id);
CREATE INDEX IF NOT EXISTS imports_stage ON imports (stage, created_at);

CREATE TABLE IF NOT EXISTS shifts (
    employee_id text NOT NULL REFERENCES employees(id),
    starts timestamp NOT NULL,
    ends timestamp NOT NULL CHECK (ends > starts),
    import_id uuid NOT NULL REFERENCES imports(id),
    PRIMARY KEY (employee_id, starts)
);
CREATE INDEX IF NOT EXISTS shifts_calendar ON shifts (starts, ends);

INSERT INTO employees (id, name, team) VALUES
    ('E104','Анна Волкова','Поддержка'),
    ('E207','Илья Орлов','Поддержка'),
    ('E312','Мария Белова','Аналитика'),
    ('E418','Денис Крылов','Поддержка'),
    ('E526','Софья Лебедева','Аналитика'),
    ('E603','Михаил Зотов','Инфраструктура'),
    ('E714','Дарья Соколова','Инфраструктура'),
    ('E825','Павел Морозов','Инфраструктура')
ON CONFLICT DO NOTHING;
