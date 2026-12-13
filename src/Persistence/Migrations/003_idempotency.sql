ALTER TABLE imports ADD COLUMN request_key text UNIQUE, ADD COLUMN content_hash bytea;
