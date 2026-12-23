-- @contract since=v0.4.30
-- lint-allow: expand-only the trigger function deletes only rows it wrote itself; the migration removes nothing
-- lint-allow: published-tables every reference stays in the same SCFD set, which keeps history in public and its tables in scfd since 032
-- 104-subject-names: every name a subject is found by, one row each, so that a trigram index serves the lookup; an index
-- cannot read the elements of subjects.alias_keys (docs: packages/Module/Subjects/subjects.md § Finding a subject by name).
-- A row holds a matching key of the name or of an alias, or the name or the alias itself in lower case.
CREATE TABLE IF NOT EXISTS scfd.subject_names (
    subject_id uuid    NOT NULL,
    is_key     boolean NOT NULL,
    name       text    NOT NULL,
    CONSTRAINT pk_subject_names PRIMARY KEY (subject_id, is_key, name),
    CONSTRAINT fk_subject_names_subject FOREIGN KEY (subject_id) REFERENCES scfd.subjects (id) ON DELETE CASCADE
);

-- The store keeps the rows in step, so no writer of a subject has to.
CREATE OR REPLACE FUNCTION scfd.write_subject_names()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    DELETE FROM scfd.subject_names stored WHERE stored.subject_id = NEW.id
        AND stored.name <> ALL (CASE WHEN stored.is_key THEN NEW.alias_keys || NEW.name_key
            ELSE ARRAY(SELECT lower(n.name) FROM unnest(NEW.aliases || NEW.name) AS n(name)) END);
    INSERT INTO scfd.subject_names (subject_id, is_key, name)
    SELECT NEW.id, true, k.name FROM unnest(NEW.alias_keys || NEW.name_key) AS k(name) WHERE k.name <> ''
    UNION
    SELECT NEW.id, false, lower(n.name) FROM unnest(NEW.aliases || NEW.name) AS n(name)
    ON CONFLICT DO NOTHING;
    RETURN NULL;
END
$$;

CREATE OR REPLACE TRIGGER trg_subjects_write_names
AFTER INSERT OR UPDATE OF name, name_key, aliases, alias_keys ON scfd.subjects
FOR EACH ROW EXECUTE FUNCTION scfd.write_subject_names();

INSERT INTO scfd.subject_names (subject_id, is_key, name)
SELECT s.id, true, k.name FROM scfd.subjects s, unnest(s.alias_keys || s.name_key) AS k(name) WHERE k.name <> ''
UNION
SELECT s.id, false, lower(n.name) FROM scfd.subjects s, unnest(s.aliases || s.name) AS n(name)
ON CONFLICT DO NOTHING;

CREATE INDEX IF NOT EXISTS ix_subject_names_key ON scfd.subject_names USING gin (name gin_trgm_ops) WHERE is_key;
CREATE INDEX IF NOT EXISTS ix_subject_names_name ON scfd.subject_names USING gin (name gin_trgm_ops) WHERE NOT is_key;
