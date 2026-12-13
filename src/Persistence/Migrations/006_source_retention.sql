ALTER TABLE imports ALTER COLUMN content DROP NOT NULL;
ALTER TABLE imports ADD CONSTRAINT active_source_required
    CHECK (content IS NOT NULL OR stage IN ('Imported','Rejected','Failed'));
CREATE INDEX imports_expirable ON imports(updated_at)
    WHERE content IS NOT NULL AND stage IN ('Imported','Rejected','Failed');
