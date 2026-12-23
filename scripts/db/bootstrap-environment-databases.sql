-- Run on the Common server as its Entra administrator. Pass the two principal IDs from the Retail output.
\set ON_ERROR_STOP on
BEGIN;

DO $$ BEGIN
  IF current_database() <> 'postgres' THEN
    RAISE EXCEPTION 'Dev role registration must start in the postgres database';
  END IF;
END $$;

SELECT pg_advisory_xact_lock(hashtext('sankrav.retail.dev.roles'));

CREATE TEMP TABLE desired_dev_roles (role_name name PRIMARY KEY, object_id uuid NOT NULL UNIQUE) ON COMMIT DROP;
INSERT INTO desired_dev_roles VALUES
  ('retail_app', :'app_dev_oid'),
  ('retail_migrator', :'mig_dev_oid');

-- A PostgreSQL role with a matching name must already have the intended Entra mapping.
SELECT format(
  'SELECT * FROM pg_catalog.pgaadauth_create_principal_with_oid(%L, %L, %L, false, false)',
  role_name, object_id, 'service'
)
FROM desired_dev_roles AS desired
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = desired.role_name)
\gexec

DO $$ BEGIN
  IF EXISTS (
    SELECT FROM desired_dev_roles AS desired
    LEFT JOIN pg_catalog.pgaadauth_list_principals(false) AS principal
      ON principal.rolname = desired.role_name AND principal.objectid = desired.object_id::text
        AND principal.principaltype = 'service' AND principal.isadmin = 0
    LEFT JOIN pg_roles AS db_role ON db_role.rolname = desired.role_name
    WHERE principal.rolname IS NULL OR db_role.oid IS NULL OR NOT db_role.rolcanlogin
      OR db_role.rolsuper OR db_role.rolcreatedb OR db_role.rolcreaterole OR db_role.rolbypassrls OR db_role.rolreplication
      OR EXISTS (SELECT FROM pg_auth_members WHERE member = db_role.oid)
  ) THEN
    RAISE EXCEPTION 'Unexpected Dev managed-identity mapping or role privileges';
  END IF;
END $$;

REVOKE ALL ON DATABASE sankrav_retail FROM PUBLIC;
REVOKE ALL ON DATABASE sankrav_retail FROM retail_app, retail_migrator;
GRANT CONNECT ON DATABASE sankrav_retail TO retail_app, retail_migrator;
ALTER ROLE retail_app CONNECTION LIMIT 15;
ALTER ROLE retail_migrator CONNECTION LIMIT 3;

-- Abort rather than altering the ACLs of any other product.
DO $$ BEGIN
  IF EXISTS (
    SELECT FROM pg_database d CROSS JOIN desired_dev_roles r
    WHERE d.datname LIKE 'sankrav\_%' AND d.datname <> 'sankrav_retail'
      AND has_database_privilege(r.role_name, d.oid, 'CONNECT')
  ) THEN
    RAISE EXCEPTION 'Retail principal can open another product database';
  END IF;
END $$;
COMMIT;

\connect sankrav_retail
BEGIN;
REVOKE ALL ON SCHEMA public FROM PUBLIC, retail_app;
ALTER SCHEMA public OWNER TO retail_migrator;
GRANT USAGE ON SCHEMA public TO retail_app;
COMMIT;
