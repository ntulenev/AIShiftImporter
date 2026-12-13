ALTER TABLE imports ADD COLUMN model_started boolean NOT NULL DEFAULT false;
UPDATE imports SET model_started=true WHERE stage='Processing' AND attempt>0;
