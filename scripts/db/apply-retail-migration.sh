#!/usr/bin/env bash
set -euo pipefail

[[ "$1" == merchant ]]
host="${Database__Host:?}"
port="${Database__Port:-5432}"
database="${Database__Database:?}"
migrator="${Database__Username:?}"
runtime=retail_app
[[ "$host" == psql-sankrav-common-dev.postgres.database.azure.com && "$port" == 5432 ]]
[[ "$database" == sankrav_retail && "$migrator" == retail_migrator && "${Database__UseEntraAuth:-}" == true ]]

# Kubernetes projects a federated token file. Container Apps provides an identity endpoint.
request_token() {
  if [[ -n "${AZURE_FEDERATED_TOKEN_FILE:-}" ]]; then
    # curl reads the assertion from the file, which keeps it out of the process arguments.
    [[ -s "$AZURE_FEDERATED_TOKEN_FILE" && -r "$AZURE_FEDERATED_TOKEN_FILE" ]] || {
      printf 'The federated token file is missing, empty or unreadable.\n' >&2
      return 1
    }
    local authority="${AZURE_AUTHORITY_HOST:-https://login.microsoftonline.com/}"
    curl --proto '=https' --silent --show-error --fail --max-time 15 \
      --data-urlencode "grant_type=client_credentials" \
      --data-urlencode "client_id=${AZURE_CLIENT_ID:?}" \
      --data-urlencode "scope=https://ossrdbms-aad.database.windows.net/.default" \
      --data-urlencode "client_assertion_type=urn:ietf:params:oauth:client-assertion-type:jwt-bearer" \
      --data-urlencode "client_assertion@$AZURE_FEDERATED_TOKEN_FILE" \
      "${authority%/}/${AZURE_TENANT_ID:?}/oauth2/v2.0/token"
    return
  fi

  curl --silent --show-error --fail --max-time 15 --get \
    --header "X-IDENTITY-HEADER: ${IDENTITY_HEADER:?}" \
    --data-urlencode "resource=https://ossrdbms-aad.database.windows.net" \
    --data-urlencode "api-version=2019-08-01" \
    --data-urlencode "client_id=${AZURE_CLIENT_ID:?}" "${IDENTITY_ENDPOINT:?}"
}

# Fetch a fresh password for psql after the bundle has finished.
/app/efbundle
token="$(
  request_token |
    jq -er '.access_token | select(type == "string" and length > 0)'
)"

PGPASSWORD="$token" PGCONNECT_TIMEOUT=15 PGSSLMODE=verify-full PGSSLROOTCERT=/etc/ssl/certs/ca-certificates.crt \
  psql -X --no-password --host "$host" --port "$port" --dbname "$database" --username "$migrator" \
    -v ON_ERROR_STOP=1 -v migrator="$migrator" -v runtime="$runtime" \
    -f /app/post-migration-runtime-grants.sql
