\set ON_ERROR_STOP on
-- Run with psql against a dedicated demo database. All changes commit together.
BEGIN;
SET LOCAL TIME ZONE 'UTC';
SELECT pg_advisory_xact_lock(5176001);
CREATE TABLE IF NOT EXISTS migrations (name text PRIMARY KEY);
SELECT NOT EXISTS (SELECT FROM migrations WHERE name='Persistence.Migrations.001_imports.sql') AS need_base \gset
\if :need_base
    \ir ../src/Persistence/Migrations/001_imports.sql
    INSERT INTO migrations VALUES ('Persistence.Migrations.001_imports.sql');
\endif
SELECT NOT EXISTS (SELECT FROM migrations WHERE name='Persistence.Migrations.002_token_usage.sql') AS need_usage \gset
\if :need_usage
    \ir ../src/Persistence/Migrations/002_token_usage.sql
    INSERT INTO migrations VALUES ('Persistence.Migrations.002_token_usage.sql');
\endif

SELECT NOT EXISTS (SELECT FROM migrations WHERE name='Persistence.Migrations.003_idempotency.sql') AS need_003_idempotency \gset
\if :need_003_idempotency
    \ir ../src/Persistence/Migrations/003_idempotency.sql
    INSERT INTO migrations VALUES ('Persistence.Migrations.003_idempotency.sql');
\endif
SELECT NOT EXISTS (SELECT FROM migrations WHERE name='Persistence.Migrations.004_trace_context.sql') AS need_004_trace_context \gset
\if :need_004_trace_context
    \ir ../src/Persistence/Migrations/004_trace_context.sql
    INSERT INTO migrations VALUES ('Persistence.Migrations.004_trace_context.sql');
\endif
SELECT NOT EXISTS (SELECT FROM migrations WHERE name='Persistence.Migrations.005_model_guard.sql') AS need_005_model_guard \gset
\if :need_005_model_guard
    \ir ../src/Persistence/Migrations/005_model_guard.sql
    INSERT INTO migrations VALUES ('Persistence.Migrations.005_model_guard.sql');
\endif
SELECT NOT EXISTS (SELECT FROM migrations WHERE name='Persistence.Migrations.006_source_retention.sql') AS need_006_source_retention \gset
\if :need_006_source_retention
    \ir ../src/Persistence/Migrations/006_source_retention.sql
    INSERT INTO migrations VALUES ('Persistence.Migrations.006_source_retention.sql');
\endif

CREATE TABLE IF NOT EXISTS demo_runs (name text PRIMARY KEY, created_at timestamptz NOT NULL DEFAULT now());
SELECT EXISTS (SELECT FROM demo_runs WHERE name='month-v1') AS already_loaded \gset
\if :already_loaded
    \echo 'Month already loaded. No changes.'
\else
    DO $guard$
    BEGIN
        IF EXISTS (SELECT FROM imports) OR EXISTS (SELECT FROM token_usage) OR EXISTS (SELECT FROM shifts) THEN
            RAISE EXCEPTION 'Choose an empty staging database. Existing activity detected.';
        END IF;
    END
    $guard$;


    LOCK TABLE shifts IN SHARE ROW EXCLUSIVE MODE;
    DO $seed$
    DECLARE
        staff record;
        age int;
        received date;
        workday date;
        at_time timestamptz;
        resolved timestamptz;
        starts_at timestamp;
        ends_at timestamp;
        source_id text;
        start_text text;
        end_text text;
        original text;
        label text;
        state text;
        route text;
        problem text;
        rows_json jsonb;
        timeline jsonb;
        job_id uuid;
        input_count int;
        output_count int;
        use_ai boolean;
        sequence_no int;
        slot_no int;
        skew int;
    BEGIN
        FOR age IN REVERSE 29..0 LOOP
            received := current_date - age;
            workday := received + 3;
            FOR staff IN
                SELECT id, name, team, row_number() OVER (ORDER BY id)::int AS idx
                FROM employees WHERE id IN ('E104','E207','E312','E418','E526','E603','E714','E825')
                ORDER BY id
            LOOP
                -- Rotating days off, lighter weekend uploads and a mix of early, late and overnight duty.
                IF (age + staff.idx * 3) % 7 IN (0, 1) THEN CONTINUE; END IF;
                sequence_no := (29 - age) * 8 + staff.idx;
                skew := (age * 2371 + staff.idx * 877 + age * staff.idx * 61) % 1901;
                slot_no := (age + staff.idx) % 5;
                starts_at := workday + (ARRAY[time '08:00',time '09:00',time '14:00',time '20:00',time '08:00'])[slot_no+1];
                ends_at := starts_at + CASE WHEN slot_no=3 THEN interval '12 hours' ELSE interval '8 hours' END;
                IF EXISTS (SELECT FROM shifts WHERE employee_id=staff.id AND starts < ends_at AND ends > starts_at)
                    THEN CONTINUE;
                END IF;

                at_time := received + time '06:00' + (staff.idx * 62 + skew % 60) * interval '1 minute';
                IF age=0 THEN
                    at_time := received + (now() - received::timestamptz) * (staff.idx / 10.0);
                END IF;
                resolved := least(now(), at_time + (12 + skew % 55) * interval '1 second');
                job_id := md5('month-v1/' || received || '/' || staff.id)::uuid;
                start_text := to_char(starts_at, 'HH24:MI');
                end_text := to_char(ends_at, 'HH24:MI');
                state := CASE
                    WHEN age IN (0,1,3,6) AND staff.idx=(age % 3)+2 THEN 'Pending'
                    WHEN sequence_no % 31=0 THEN 'Rejected'
                    WHEN sequence_no % 47=0 THEN 'Failed'
                    ELSE 'Imported'
                END;
                use_ai := state<>'Imported' OR (sequence_no + age / 3) %
                    (CASE WHEN extract(isodow FROM received)>5 THEN 3 ELSE 5 END) < 2;
                route := CASE WHEN use_ai THEN 'agent' ELSE 'csv' END;
                IF state='Imported' AND sequence_no % 13=0 THEN route := 'manual'; END IF;
                source_id := CASE WHEN state IN ('Pending','Rejected') OR route='manual'
                    THEN 'E9' || (10 + sequence_no % 83) ELSE staff.id END;
                label := lower(staff.team) || '-' || to_char(workday, 'YYYYMMDD') || '-' || staff.idx;
                problem := NULL;
                IF use_ai THEN
                    label := label || '.txt';
                    original := format('Duty for %s on %s from %s to %s local time.',
                        source_id, workday, start_text, end_text);
                ELSE
                    label := label || '.csv';
                    original := 'employee_id,shift_date,start_time,end_time' || chr(10) ||
                        concat_ws(',', source_id, workday, start_text, end_text);
                END IF;

                timeline := jsonb_build_array(jsonb_build_object('Action','Upload received',
                    'Detail',octet_length(original) || ' bytes · attempt 1'));
                IF use_ai THEN
                    timeline := timeline || jsonb_build_object('Action','read_file','Detail',original);
                    FOR step IN 1..(CASE WHEN state='Failed' THEN 1 ELSE 2 END) LOOP
                        input_count := 345 + (skew + step * 121) % 610 + 110 * step;
                        output_count := CASE WHEN step=1 THEN 32 + skew % 47 ELSE 111 + skew % 109 END;
                        INSERT INTO token_usage(import_id,attempt,turn,model,recorded_at,input_tokens,
                                                output_tokens,total_tokens)
                        VALUES (job_id,1,step,'gpt-5.4-mini',least(resolved,at_time + step * interval '4 seconds'),
                                input_count,output_count,input_count + output_count);
                        timeline := timeline || jsonb_build_object('Action','Step ' || step || ' · gpt-5.4-mini',
                            'Detail',(CASE WHEN step=1 THEN 'lookup_employees' ELSE 'submit_roster' END)
                                || ' · ' || (input_count + output_count) || ' tokens');
                        IF step=1 THEN
                            timeline := timeline || jsonb_build_object('Action','lookup_employees','Detail',
                                source_id || ' — ' || CASE WHEN source_id=staff.id THEN staff.name ELSE 'not found' END);
                        ELSE
                            timeline := timeline || jsonb_build_object('Action','Source evidence','Detail',original);
                        END IF;
                    END LOOP;
                ELSE
                    timeline := timeline || jsonb_build_object('Action','CSV · C#',
                        'Detail','Recognized the CSV header. Each date marks the start of a shift.');
                END IF;

                IF source_id<>staff.id THEN
                    problem := format('Employee %s is missing from the directory. Confirm the employee number.',source_id);
                    timeline := timeline || jsonb_build_object('Action','Pending','Detail',problem);
                    IF route='manual' THEN
                        timeline := timeline || jsonb_build_object('Action','Operator',
                            'Detail',format('Confirmed %s as %s.',source_id,staff.id));
                        problem := NULL;
                    END IF;
                END IF;

                rows_json := jsonb_build_array(jsonb_build_object('EmployeeId',
                    CASE WHEN route='manual' THEN staff.id ELSE source_id END,
                    'Date',workday::text,'Start',start_text,'End',end_text));
                IF state='Imported' THEN
                    timeline := timeline || jsonb_build_object('Action','PostgreSQL directory',
                        'Detail','Matched 1 of 1 employees.') ||
                        jsonb_build_object('Action','Imported','Detail','Published one shift.');
                ELSIF state='Rejected' THEN
                    problem := NULL;
                    timeline := timeline || jsonb_build_object('Action','Rejected',
                        'Detail','The operator rejected the file.');
                ELSIF state='Failed' THEN
                    problem := 'Processing timed out.';
                    rows_json := '[]'::jsonb;
                    timeline := timeline || jsonb_build_object('Action','Failed','Detail',problem);
                END IF;

                INSERT INTO imports(id,name,content,created_at,updated_at,stage,attempt,method,
                                    shift_count,issue,drafts,trace)
                VALUES (job_id,label,convert_to(original,'UTF8'),at_time,resolved,state,1,route,
                        (state='Imported')::int,problem,rows_json,timeline);
                IF state='Imported' THEN
                    INSERT INTO shifts VALUES (staff.id,starts_at,ends_at,job_id);
                END IF;
            END LOOP;
        END LOOP;
    END
    $seed$;
    INSERT INTO demo_runs(name) VALUES ('month-v1');
\endif
COMMIT;
SELECT stage, count(*) AS files, sum(shift_count) AS shifts FROM imports GROUP BY stage ORDER BY stage;
SELECT count(DISTINCT recorded_at::date) AS days, count(*) AS model_calls,
       sum(total_tokens) AS tokens FROM token_usage;
