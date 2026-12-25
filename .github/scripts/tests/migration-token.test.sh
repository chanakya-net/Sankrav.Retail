#!/usr/bin/env bash
# Runs both migration scripts against local token servers, once per sign-in mode,
# and checks what reaches the servers, psql and the process arguments.
set -euo pipefail

repository_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
work="$(mktemp -d)"
server=
cleanup() {
  if [[ -n "$server" ]]; then
    kill "$server" 2>/dev/null || true
    wait "$server" 2>/dev/null || true
  fi
  rm -rf -- "$work"
}
trap cleanup EXIT

fail() {
  printf '%s\n' "$1" >&2
  exit 1
}

# Trusted only through CURL_CA_BUNDLE in the environment each migration runs with.
openssl req -x509 -newkey rsa:2048 -nodes -days 1 -subj /CN=127.0.0.1 -addext 'subjectAltName=IP:127.0.0.1' \
  -keyout "$work/server.key" -out "$work/server.pem" 2>/dev/null

# Both listeners answer either method and record what they receive, so a request sent to the wrong one is seen.
cat >"$work/server.py" <<'PY'
import http.server, json, os, ssl, sys, threading, urllib.parse

work = sys.argv[1]


class TokenServer(http.server.BaseHTTPRequestHandler):
    def answer(self, form, access_token):
        with open(f"{work}/request.json", "w") as record:
            json.dump({
                "scheme": self.server.scheme,
                "method": self.command,
                "path": self.path.split("?")[0],
                "identity_header": self.headers.get("X-IDENTITY-HEADER"),
                "form": dict(urllib.parse.parse_qsl(form, keep_blank_values=True)),
            }, record)
        refused = "/refused/" in self.path
        body = json.dumps({} if "/empty/" in self.path else {"access_token": access_token}).encode()
        self.send_response(400 if refused else 200)
        # Without a length, newer OpenSSL reports the end of a TLS reply as an error.
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        self.answer(self.path.partition("?")[2], "dummy-container-apps-database-token")

    def do_POST(self):
        self.answer(self.rfile.read(int(self.headers["Content-Length"])).decode(), "dummy-federated-database-token")

    def log_message(self, *arguments):
        pass


plain = http.server.HTTPServer(("127.0.0.1", 0), TokenServer)
plain.scheme = "http"
secure = http.server.HTTPServer(("127.0.0.1", 0), TokenServer)
secure.scheme = "https"
context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
context.load_cert_chain(f"{work}/server.pem", f"{work}/server.key")
secure.socket = context.wrap_socket(secure.socket, server_side=True)
with open(f"{work}/ports.tmp", "w") as ports:
    ports.write(f"{plain.server_port} {secure.server_port}\n")
os.rename(f"{work}/ports.tmp", f"{work}/ports")
threading.Thread(target=plain.serve_forever, daemon=True).start()
secure.serve_forever()
PY
python3 "$work/server.py" "$work" &
server=$!
for _ in {1..50}; do
  if [[ -s "$work/ports" ]]; then break; fi
  sleep 0.1
done
[[ -s "$work/ports" ]] || fail 'The token servers did not start.'
read -r http_port https_port <"$work/ports"
container_apps_origin="http://127.0.0.1:$http_port"
authority="https://127.0.0.1:$https_port"

mkdir "$work/bin" "$work/app"
real_curl="$(command -v curl)"
cat >"$work/bin/curl" <<MOCK
#!/usr/bin/env bash
printf '%s\n' "\$@" >"$work/curl-arguments"
exec "$real_curl" "\$@"
MOCK
cat >"$work/bin/psql" <<MOCK
#!/usr/bin/env bash
printf '%s\n' "\$@" >"$work/psql-arguments"
printf '%s' "\$PGPASSWORD" >"$work/password"
MOCK
printf '#!/usr/bin/env bash\ntouch "%s/bundle-ran"\n' "$work" >"$work/app/efbundle"
chmod +x "$work/bin/curl" "$work/bin/psql" "$work/app/efbundle"
for script in apply-retail-migration.sh apply-dev-migration.sh; do
  sed "s#/app/#$work/app/#g" "$repository_root/scripts/db/$script" >"$work/$script"
done

# The reserved characters prove that the assertion is form-encoded.
assertion='dummy-header.pay+load/&=.signature'
printf '%s' "$assertion" >"$work/federated token"
: >"$work/empty-token"

# Usage: migrate <script> [NAME=value...]. The environment holds nothing else.
migrate() {
  local script="$1"
  shift
  local database=sankrav_retail username=retail_migrator
  if [[ "$script" == apply-dev-migration.sh ]]; then
    database=intelibill_dev
    username=id-migrator-dev
  fi
  rm -f "$work/request.json" "$work/password" "$work/curl-arguments" "$work/psql-arguments" "$work/bundle-ran"
  env -i PATH="$work/bin:$PATH" CURL_CA_BUNDLE="$work/server.pem" Database__Host=psql-sankrav-common-dev.postgres.database.azure.com \
    Database__Database="$database" Database__Username="$username" Database__UseEntraAuth=true \
    "$@" bash "$work/$script" "$operation" >"$work/output" 2>&1
}

expect_no_secrets() {
  local description="$1" secret captured
  for captured in "$work/curl-arguments" "$work/psql-arguments" "$work/output"; do
    [[ -e "$captured" ]] || continue
    for secret in "$assertion" dummy-container-apps-database-token dummy-federated-database-token; do
      if grep -Fq -- "$secret" "$captured"; then
        fail "A secret reached ${captured##*/}: $description"
      fi
    done
  done
}

refuse() {
  local description="$1"
  shift
  if migrate "$@"; then fail "Expected a refusal: $description"; fi
  [[ ! -e "$work/psql-arguments" ]] || fail "psql ran after a refusal: $description"
  expect_no_secrets "$description"
}

operation=merchant
for script in apply-retail-migration.sh apply-dev-migration.sh; do
  container_apps=("IDENTITY_ENDPOINT=$container_apps_origin/msi/token" IDENTITY_HEADER=local-header)
  federated=("AZURE_FEDERATED_TOKEN_FILE=$work/federated token" "AZURE_AUTHORITY_HOST=$authority/")
  client=AZURE_CLIENT_ID=migrator-client
  tenant=AZURE_TENANT_ID=tenant-one

  # An empty token file setting counts as absent.
  for absent in UNRELATED= AZURE_FEDERATED_TOKEN_FILE=; do
    migrate "$script" "${container_apps[@]}" "$client" "$absent" || fail "$script: Container Apps sign-in failed."
    jq -e '. == {scheme: "http", method: "GET", path: "/msi/token", identity_header: "local-header", form: {
      resource: "https://ossrdbms-aad.database.windows.net", "api-version": "2019-08-01", client_id: "migrator-client"
    }}' "$work/request.json" >/dev/null || fail "$script: the Container Apps request changed."
    [[ "$(cat "$work/password")" == dummy-container-apps-database-token ]] ||
      fail "$script: psql did not get the Container Apps token."
    expect_no_secrets "$script Container Apps sign-in"
  done

  # The federated file wins, with or without a trailing slash on the authority.
  for host in "$authority" "$authority/"; do
    migrate "$script" "${container_apps[@]}" "${federated[@]}" "AZURE_AUTHORITY_HOST=$host" "$client" "$tenant" ||
      fail "$script: federated sign-in failed."
    jq -e --arg assertion "$assertion" '. == {scheme: "https", method: "POST", path: "/tenant-one/oauth2/v2.0/token",
      identity_header: null, form: {
      grant_type: "client_credentials", client_id: "migrator-client",
      scope: "https://ossrdbms-aad.database.windows.net/.default",
      client_assertion_type: "urn:ietf:params:oauth:client-assertion-type:jwt-bearer", client_assertion: $assertion
    }}' "$work/request.json" >/dev/null || fail "$script: unexpected federated token request."
    [[ "$(cat "$work/password")" == dummy-federated-database-token ]] || fail "$script: psql did not get the federated token."
    expect_no_secrets "$script federated sign-in"
  done

  refuse 'Container Apps without a client' "$script" "${container_apps[@]}"
  refuse 'Container Apps without an endpoint' "$script" IDENTITY_HEADER=local-header "$client"
  refuse 'Container Apps rejection' "$script" \
    "IDENTITY_ENDPOINT=$container_apps_origin/refused/token" IDENTITY_HEADER=local-header "$client"
  refuse 'federated without a tenant' "$script" "${container_apps[@]}" "${federated[@]}" "$client"
  refuse 'federated without a client' "$script" "${container_apps[@]}" "${federated[@]}" "$tenant"
  refuse 'missing token file' "$script" "${container_apps[@]}" "${federated[@]}" "$client" "$tenant" \
    "AZURE_FEDERATED_TOKEN_FILE=$work/absent"
  refuse 'empty token file' "$script" "${container_apps[@]}" "${federated[@]}" "$client" "$tenant" \
    "AZURE_FEDERATED_TOKEN_FILE=$work/empty-token"
  # A plain HTTP authority is refused before anything is sent, with no fallback to Container Apps.
  refuse 'HTTP authority' "$script" "${container_apps[@]}" "${federated[@]}" "$client" "$tenant" \
    "AZURE_AUTHORITY_HOST=$container_apps_origin/"
  [[ -e "$work/curl-arguments" && ! -e "$work/request.json" ]] || fail "$script: a request was sent for an HTTP authority."
  refuse 'authority rejection' "$script" "${container_apps[@]}" "${federated[@]}" "$client" AZURE_TENANT_ID=refused
  refuse 'response without a token' "$script" "${container_apps[@]}" "${federated[@]}" "$client" AZURE_TENANT_ID=empty
done

# The database check signs in the same way, but runs no migration and no grants.
federated=("AZURE_FEDERATED_TOKEN_FILE=$work/federated token" "AZURE_AUTHORITY_HOST=$authority/")
migrate apply-retail-migration.sh "${federated[@]}" "$client" "$tenant" || fail 'The migration failed.'
[[ -e "$work/bundle-ran" ]] || fail 'The migration did not run its bundle.'
grep -Fq post-migration-runtime-grants.sql "$work/psql-arguments" || fail 'The migration did not set the grants.'
operation=check-database
migrate apply-retail-migration.sh "${federated[@]}" "$client" "$tenant" || fail 'The database check failed.'
[[ "$(cat "$work/password")" == dummy-federated-database-token ]] || fail 'The database check did not sign in.'
[[ ! -e "$work/bundle-ran" ]] || fail 'The database check ran the migration.'
if grep -Fq -- .sql "$work/psql-arguments"; then fail 'The database check ran a script.'; fi
operation=anything-else
refuse 'an unknown operation' apply-retail-migration.sh "${federated[@]}" "$client" "$tenant"

printf 'Migration sign-in contracts passed.\n'
