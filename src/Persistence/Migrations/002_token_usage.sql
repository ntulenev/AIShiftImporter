-- Keep billing independent of source-file retention. Each new attempt can incur additional usage.
CREATE TABLE token_usage (
    import_id uuid NOT NULL,
    attempt int NOT NULL,
    turn int NOT NULL,
    model text NOT NULL,
    recorded_at timestamptz NOT NULL DEFAULT clock_timestamp(),
    input_tokens int CHECK(input_tokens >= 0),
    output_tokens int CHECK(output_tokens >= 0),
    total_tokens int CHECK(total_tokens >= 0),
    PRIMARY KEY (import_id, attempt, turn)
);
CREATE INDEX token_usage_recorded ON token_usage (recorded_at);

-- Versions before 0.6 kept only totals in the timeline. Use the job timestamp as a date approximation.
INSERT INTO token_usage (import_id, attempt, turn, model, recorded_at, total_tokens)
SELECT i.id, i.attempt, (regexp_match(item->>'Action', '([0-9]+) · '))[1]::int,
       split_part(item->>'Action', ' · ', 2), i.updated_at,
       (regexp_match(item->>'Detail', ' · ([0-9]+) '))[1]::int
FROM imports i CROSS JOIN LATERAL jsonb_array_elements(i.trace) item
WHERE item->>'Action' ~ '^[^0-9]+[0-9]+ · '
  AND item->>'Detail' ~ '^(table_read|lookup_employees|submit_roster) · [1-9][0-9]* '
ON CONFLICT DO NOTHING;
