-- Turns hiking_path_staging_<region> (written by osm2pgsql) into the partition of "HikingPath" for that
-- region, within a storage limit for all regions together.
--
-- psql variables:
--   region     region name, [a-z][a-z0-9_]*, e.g. alps
--   max_bytes  limit for all region partitions together, tables plus indexes
--
-- Rules, in order:
--   1. An import that is empty, or larger than the limit on its own, is refused. The current data stays.
--   2. While the other regions plus the new one exceed the limit, the region viewed least recently is dropped.
--   3. The region's old partition is dropped and the staging table is attached in its place.
--

\set ON_ERROR_STOP on

-- psql does not substitute variables inside the DO block's dollar quotes, so they travel as settings.
SELECT set_config('gaku.region', :'region', false),
       set_config('gaku.max_bytes', :'max_bytes', false);

BEGIN;

-- One swap or purge at a time.
SELECT pg_advisory_xact_lock(hashtext('gaku_hiking_path_swap'));

DO $$
DECLARE
    v_region      text   := current_setting('gaku.region');
    v_staging     text   := 'hiking_path_staging_' || current_setting('gaku.region');
    v_partition   text   := 'hiking_path_' || current_setting('gaku.region');
    v_max_bytes   bigint := current_setting('gaku.max_bytes')::bigint;
    v_new_bytes   bigint;
    v_new_count   bigint;
    v_other_bytes bigint;
    v_victim      text;
    v_index       record;
BEGIN
    IF to_regclass(quote_ident(v_staging)) IS NULL THEN
        RAISE EXCEPTION 'No staging table % to swap in.', v_staging;
    END IF;

    -- Shape the staging table like "HikingPath". The same primary key lets ATTACH adopt the index
    -- instead of building a second one. The CHECK lets ATTACH skip its scan of every row, which would
    -- otherwise run after the DROPs below, and those lock "HikingPath" against map reads until COMMIT.
    EXECUTE format('ALTER TABLE %I ADD COLUMN region text NOT NULL DEFAULT %L CONSTRAINT region_check CHECK (region = %L)',
        v_staging, v_region, v_region);
    EXECUTE format('ALTER TABLE %I ALTER COLUMN region DROP DEFAULT, ADD PRIMARY KEY (region, osm_id)', v_staging);
    EXECUTE format('ANALYZE %I', v_staging);

    EXECUTE format('SELECT count(*) FROM %I', v_staging) INTO v_new_count;
    v_new_bytes := pg_total_relation_size(to_regclass(quote_ident(v_staging)));

    -- Rule 1
    IF v_new_count = 0 THEN
        RAISE EXCEPTION 'The import of region % holds no paths. Keeping the current data.', v_region;
    END IF;
    IF v_new_bytes > v_max_bytes THEN
        RAISE EXCEPTION 'Region % needs % on its own, more than the limit of %. Keeping the current data.',
            v_region, pg_size_pretty(v_new_bytes), pg_size_pretty(v_max_bytes);
    END IF;

    -- Rule 2
    LOOP
        SELECT coalesce(sum(pg_total_relation_size(c.oid)), 0) INTO v_other_bytes
        FROM pg_inherits i
        JOIN pg_class c ON c.oid = i.inhrelid
        WHERE i.inhparent = '"HikingPath"'::regclass
          AND c.relname <> v_partition;

        EXIT WHEN v_other_bytes + v_new_bytes <= v_max_bytes;

        SELECT r.region INTO v_victim
        FROM "HikingPathRegion" r
        WHERE r.region <> v_region
        ORDER BY r.last_viewed_at
        LIMIT 1;

        IF v_victim IS NULL THEN
            RAISE EXCEPTION 'Other regions use % but none is recorded in "HikingPathRegion" to evict. Keeping the current data.',
                pg_size_pretty(v_other_bytes);
        END IF;

        RAISE WARNING 'Evicting region %, viewed least recently, to keep all regions under %.',
            v_victim, pg_size_pretty(v_max_bytes);
        EXECUTE format('DROP TABLE IF EXISTS %I', 'hiking_path_' || v_victim);
        DELETE FROM "HikingPathRegion" WHERE region = v_victim;
    END LOOP;

    -- Rule 3. Dropping the old partition frees its disk space at once.
    EXECUTE format('DROP TABLE IF EXISTS %I', v_partition);
    EXECUTE format('ALTER TABLE %I RENAME TO %I', v_staging, v_partition);

    -- Index names follow the partition, so the next import's staging table can reuse the staging names.
    -- Besides the primary key, osm2pgsql builds only the GiST index on geom.
    FOR v_index IN
        SELECT ic.relname AS name, x.indisprimary AS is_primary
        FROM pg_index x
        JOIN pg_class ic ON ic.oid = x.indexrelid
        WHERE x.indrelid = to_regclass(quote_ident(v_partition))
    LOOP
        EXECUTE format('ALTER INDEX %I RENAME TO %I', v_index.name,
            v_partition || CASE WHEN v_index.is_primary THEN '_pkey' ELSE '_geom_idx' END);
    END LOOP;

    EXECUTE format('ALTER TABLE "HikingPath" ATTACH PARTITION %I FOR VALUES IN (%L)', v_partition, v_region);

    -- A new region counts as just viewed, so the next import does not evict it first. A re-import keeps
    -- last_viewed_at: importing is not viewing.
    INSERT INTO "HikingPathRegion" (region, imported_at, size_bytes, path_count, last_viewed_at)
    VALUES (v_region, now(), v_new_bytes, v_new_count, now())
    ON CONFLICT (region) DO UPDATE
        SET imported_at = EXCLUDED.imported_at,
            size_bytes  = EXCLUDED.size_bytes,
            path_count  = EXCLUDED.path_count;

    RAISE NOTICE 'Region %: % paths, %. All regions: % of %.',
        v_region, v_new_count, pg_size_pretty(v_new_bytes),
        pg_size_pretty(v_other_bytes + v_new_bytes), pg_size_pretty(v_max_bytes);
END
$$;

COMMIT;
