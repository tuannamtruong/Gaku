-- Deletes the hiking paths of one region or all.
--
-- psql variable:
--   region   the region to delete, e.g. alps, or all for every region. Empty is an error, so a value that
--            went missing on the way cannot delete everything.

\set ON_ERROR_STOP on

SELECT set_config('gaku.region', :'region', false);

BEGIN;

SELECT pg_advisory_xact_lock(hashtext('gaku_hiking_path_swap'));

DO $$
DECLARE
    v_region    text := current_setting('gaku.region');
    v_partition record;
BEGIN
    IF v_region = '' THEN
        RAISE EXCEPTION 'No region given: pass a region, or all for every region';
    END IF;

    FOR v_partition IN
        SELECT c.relname AS name
        FROM pg_inherits i
        JOIN pg_class c ON c.oid = i.inhrelid
        WHERE i.inhparent = '"HikingPath"'::regclass
          AND (v_region = 'all' OR c.relname = 'hiking_path_' || v_region)
    LOOP
        RAISE NOTICE 'Dropping %', v_partition.name;
        EXECUTE format('DROP TABLE %I', v_partition.name);
    END LOOP;

    DELETE FROM "HikingPathRegion" WHERE v_region = 'all' OR region = v_region;
END
$$;

COMMIT;
