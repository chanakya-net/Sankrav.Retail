#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
guard="$script_dir/../guard-dev-live-settings.sh"
work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT
export PATH="$work:$PATH"
export MOCK_LIVE_SETTINGS="$work/observed.json"
export MOCK_EXISTING_APPS='[]'

cat >"$work/az" <<'MOCK'
#!/usr/bin/env bash
set -euo pipefail
case "$1 $2" in
  'containerapp show') cat "$MOCK_LIVE_SETTINGS" ;;
  'containerapp list') printf '%s\n' "$MOCK_EXISTING_APPS" ;;
  *) exit 1 ;;
esac
MOCK
chmod +x "$work/az"
cat >"$MOCK_LIVE_SETTINGS" <<'JSON'
{
  "latest": "api--2",
  "ready": "api--2",
  "containers": [{"name": "api", "image": "ghcr.io/retail/api:released"}],
  "env": [
    {"name": "Email__Port", "value": "587"},
    {"name": "Email__Password", "secretRef": "smtp-pass"}
  ],
  "secrets": [
    {"name": "smtp-pass", "keyVaultUrl": "https://example.vault.azure.net/secrets/smtp", "identity": "/resourcegroups/dev"}
  ]
}
JSON
cat >"$work/preserved.json" <<'JSON'
[
  {
    "type": "azurerm_container_app",
    "change": {
      "before": {"name": "ca-retail-api-dev"},
      "after": {
        "template": [{"container": [{"name": "api", "image": "ghcr.io/retail/api:released", "env": [
          {"name": "Email__Port", "value": "587"},
          {"name": "Email__Password", "secret_name": "smtp-pass"}
        ]}]}],
        "secret": [{"name": "smtp-pass", "key_vault_secret_id": "https://example.vault.azure.net/secrets/smtp",
                    "identity": "/resourceGroups/dev"}]
      }
    }
  }
]
JSON
expect_refused() {
  local plan="$1" message="$2"
  if bash "$guard" "$plan" Sankrav-dev-Retail >"$work/result" 2>&1; then
    printf 'Expected fixture %s to be refused\n' "$plan" >&2
    exit 1
  fi
  grep -Fq "$message" "$work/result"
}

bash "$guard" "$work/preserved.json" Sankrav-dev-Retail
jq '.[0].change.after.template[0].container[0].image = "ghcr.io/retail/bootstrap:placeholder"' \
  "$work/preserved.json" >"$work/stale-image.json"
expect_refused "$work/stale-image.json" 'would change a live container image on ca-retail-api-dev'
jq '.[0].change.before.name = "ca-retail-web-dev" |
  .[0].change.after.template[0].container[0].image = "ghcr.io/retail/web:older"' \
  "$work/preserved.json" >"$work/stale-web-image.json"
expect_refused "$work/stale-web-image.json" 'would change a live container image on ca-retail-web-dev'
jq '.latest = "api--3"' "$MOCK_LIVE_SETTINGS" >"$work/pending-revision.json"
MOCK_LIVE_SETTINGS="$work/pending-revision.json" \
  expect_refused "$work/preserved.json" 'The latest revision on ca-retail-api-dev is not ready'
jq '.containers = []' "$MOCK_LIVE_SETTINGS" >"$work/live-missing-image.json"
MOCK_LIVE_SETTINGS="$work/live-missing-image.json" \
  expect_refused "$work/preserved.json" 'Could not verify live container images on ca-retail-api-dev'
jq '.[0].change.before = null | .[0].change.after.name = "ca-retail-api-dev"' \
  "$work/stale-image.json" >"$work/first-provision.json"
MOCK_LIVE_SETTINGS="$work/no-live-app" bash "$guard" "$work/first-provision.json" Sankrav-dev-Retail
MOCK_EXISTING_APPS='["ca-retail-api-dev"]' \
  expect_refused "$work/first-provision.json" 'already exists in Azure'
jq '.[0].change.after.secret=[]' "$work/preserved.json" >"$work/missing-secret.json"
expect_refused "$work/missing-secret.json" 'would change live mail settings'
jq '.[0].change.after.template[0].container[0].env[0].value="465"' "$work/preserved.json" >"$work/port.json"
expect_refused "$work/port.json" 'would change live mail settings'
jq 'del(.[0].change.after)' "$work/preserved.json" >"$work/deleted.json"
expect_refused "$work/deleted.json" 'would change a live container image on ca-retail-api-dev'
jq '.env = [{name: "Identity__OutboxKey", secretRef: "identity-outbox-key"}] |
  .secrets[0].name = "identity-outbox-key"' "$MOCK_LIVE_SETTINGS" >"$work/live-outbox.json"
jq '.[0].change.before.name = "ca-retail-api-dev"' "$work/preserved.json" >"$work/missing-outbox.json"
MOCK_LIVE_SETTINGS="$work/live-outbox.json" expect_refused "$work/missing-outbox.json" 'would change live mail settings'

jq '. + {external:true, allowInsecure:false, targetPort:4000,
  customDomains:[{name:"retail.example.org",bindingType:"SniEnabled",certificateId:"/managedCertificates/test"}]}' \
  "$MOCK_LIVE_SETTINGS" >"$work/web-live.json"
jq '.[0].change |= (.before.name = "ca-retail-web-dev" | .actions = ["update"] |
  .after.ingress = [{external_enabled:true, allow_insecure_connections:false, target_port:4000,
    custom_domain:[{name:"retail.example.org",certificate_binding_type:"SniEnabled",certificate_id:"/managedCertificates/test"}]}])' \
  "$work/preserved.json" >"$work/web-plan.json"
MOCK_LIVE_SETTINGS="$work/web-live.json" bash "$guard" "$work/web-plan.json" test
for mutation in '.after.ingress[0].custom_domain = []' '.after.ingress[0].custom_domain[0].certificate_id = "other"' \
  '.actions = ["delete","create"]' '.after.ingress[0].target_port = 80' '.after_unknown.ingress[0].custom_domain = true'; do
  jq ".[0].change |= ($mutation)" "$work/web-plan.json" >"$work/unsafe-web.json"
  MOCK_LIVE_SETTINGS="$work/web-live.json" expect_refused "$work/unsafe-web.json" 'Unsafe merchant ingress'
done
echo '[{"type":"azurerm_container_app_custom_domain","change":{"actions":["create"]}}]' >"$work/domain.json"
expect_refused "$work/domain.json" 'manual import'

jq '.env += [{name:"Email__FromName",value:"Sankrav Retail Dev"}]' "$MOCK_LIVE_SETTINGS" >"$work/live-label.json"
jq '.[0].change.after.template[0].container[0].env += [{name:"Email__FromName",value:"Sankrav Retail Dev"}]' \
  "$work/preserved.json" >"$work/label.json"
MOCK_LIVE_SETTINGS="$work/live-label.json" bash "$guard" "$work/label.json" test
jq '.[0].change.after.template[0].container[0].env[-1].value = "other"' "$work/label.json" >"$work/wrong-label.json"
MOCK_LIVE_SETTINGS="$work/live-label.json" expect_refused "$work/wrong-label.json" 'would change live mail settings'
echo 'Dev live settings guard passed.'

summary="$(jq -r -f "$script_dir/../public-plan-summary.jq" <<'JSON'
{"resource_changes":[
  {"mode":"managed","type":"app","name":"merchant","index":"private-key",
   "address":"private-address","change":{"actions":["update"],"after":{"url":"private-value"}}},
  {"mode":"managed","type":"app","name":"other","change":{"actions":["no-op"]}},
  {"mode":"data","type":"app","name":"lookup","change":{"actions":["read"]}}
]}
JSON
)"
[[ "$summary" == '1 × app.merchant (update)' ]]
