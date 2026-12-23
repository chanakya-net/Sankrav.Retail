#!/usr/bin/env bash
# Exercise the actual Retail EF bundle in a network-isolated PostgreSQL instance.
set -euo pipefail
cd "$(dirname "$0")/../../.."
image="${1:?Expected a locally built migration image}"
postgres_image="$(awk '$1 == "image:" && $2 ~ /^postgres:/ {print $2; exit}' src/docker/docker-compose.yml)"
pg=$(docker run -d --rm --network none -e POSTGRES_HOST_AUTH_METHOD=trust "${postgres_image:?}")
trap 'docker stop "$pg" >/dev/null' EXIT
for _ in {1..45}; do
  if docker exec "$pg" pg_isready -h 127.0.0.1 -U postgres >/dev/null 2>&1; then break; fi
  sleep 1
done
sql() {
  docker exec -i "$pg" psql -X -v ON_ERROR_STOP=1 "$@"
}
# Simulate the Entra directory lookup. PostgreSQL itself enforces roles and grants.
sql -U postgres <<'SQL'
CREATE DATABASE sankrav_retail;
CREATE DATABASE sankrav_garage;
REVOKE CONNECT ON DATABASE sankrav_garage FROM PUBLIC;
CREATE ROLE retail_app LOGIN;
CREATE ROLE retail_migrator LOGIN;
CREATE ROLE garage_app LOGIN;
CREATE FUNCTION pg_catalog.pgaadauth_list_principals(bool) RETURNS TABLE(rolname text,objectid text,principaltype text,isadmin int) LANGUAGE sql AS $$
 VALUES ('retail_app','00000000-0000-0000-0000-000000000001','service',0),
        ('retail_migrator','00000000-0000-0000-0000-000000000002','service',0)
$$;
SQL
for _ in 1 2; do
  sql -U postgres -v app_dev_oid=00000000-0000-0000-0000-000000000001 \
    -v mig_dev_oid=00000000-0000-0000-0000-000000000002 <scripts/db/bootstrap-environment-databases.sql
done
docker run --rm --network "container:$pg" -e Database__Host=127.0.0.1 -e Database__Username=retail_migrator \
  -e Database__Password=local -e Database__Database=sankrav_retail "$image" \
  --connection 'Host=127.0.0.1;Username=retail_migrator;Password=local;Database=sankrav_retail;SSL Mode=Disable'
for _ in 1 2; do
  sql -U retail_migrator -d sankrav_retail -v runtime=retail_app -v migrator=retail_migrator <scripts/db/retail-runtime-grants.sql
done
sql -U postgres -Atc "select has_database_privilege('garage_app','sankrav_retail','connect'),
  has_database_privilege('retail_app','sankrav_garage','connect')" | grep -Fx 'f|f'
echo "Retail migration and isolation passed."
