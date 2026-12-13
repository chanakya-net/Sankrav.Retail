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
  "latest": "licensing-api--2",
  "ready": "licensing-api--2",
  "containers": [{"name": "api", "image": "ghcr.io/intelibill/licensing-api:released"}],
  "env": [
    {"name": "AdminMail__Port", "value": "587"},
    {"name": "AdminMail__Password", "secretRef": "admin-mail-pass"}
  ],
  "secrets": [
    {"name": "admin-mail-pass", "keyVaultUrl": "https://example.vault.azure.net/secrets/smtp", "identity": "/resourcegroups/dev"}
  ]
}
JSON
cat >"$work/preserved.json" <<'JSON'
[
  {
    "type": "azurerm_container_app",
    "change": {
      "before": {"name": "intelibill-dev-licensing-api"},
      "after": {
        "template": [{"container": [{"name": "api", "image": "ghcr.io/intelibill/licensing-api:released", "env": [
          {"name": "AdminMail__Port", "value": "587"},
          {"name": "AdminMail__Password", "secret_name": "admin-mail-pass"}
        ]}]}],
        "secret": [{"name": "admin-mail-pass", "key_vault_secret_id": "https://example.vault.azure.net/secrets/smtp",
                    "identity": "/resourceGroups/dev"}]
      }
    }
  }
]
JSON
expect_refused() {
  local plan="$1" message="$2"
  if bash "$guard" "$plan" intelibill-dev >"$work/result" 2>&1; then
    printf 'Expected fixture %s to be refused\n' "$plan" >&2
    exit 1
  fi
  grep -Fq "$message" "$work/result"
}

bash "$guard" "$work/preserved.json" intelibill-dev
jq '.[0].change.after.template[0].container[0].image = "ghcr.io/intelibill/bootstrap:placeholder"' \
  "$work/preserved.json" >"$work/stale-image.json"
expect_refused "$work/stale-image.json" 'would change a live container image on intelibill-dev-licensing-api'
jq '.[0].change.before.name = "intelibill-dev-web" |
  .[0].change.after.template[0].container[0].image = "ghcr.io/intelibill/web:older"' \
  "$work/preserved.json" >"$work/stale-web-image.json"
expect_refused "$work/stale-web-image.json" 'would change a live container image on intelibill-dev-web'
jq '.latest = "licensing-api--3"' "$MOCK_LIVE_SETTINGS" >"$work/pending-revision.json"
MOCK_LIVE_SETTINGS="$work/pending-revision.json" \
  expect_refused "$work/preserved.json" 'The latest revision on intelibill-dev-licensing-api is not ready'
jq '.containers = []' "$MOCK_LIVE_SETTINGS" >"$work/live-missing-image.json"
MOCK_LIVE_SETTINGS="$work/live-missing-image.json" \
  expect_refused "$work/preserved.json" 'Could not verify live container images on intelibill-dev-licensing-api'
jq '.[0].change.before = null | .[0].change.after.name = "intelibill-dev-licensing-api"' \
  "$work/stale-image.json" >"$work/first-provision.json"
MOCK_LIVE_SETTINGS="$work/no-live-app" bash "$guard" "$work/first-provision.json" intelibill-dev
MOCK_EXISTING_APPS='["intelibill-dev-licensing-api"]' \
  expect_refused "$work/first-provision.json" 'already exists in Azure'
jq '.[0].change.after.secret=[]' "$work/preserved.json" >"$work/missing-secret.json"
expect_refused "$work/missing-secret.json" 'would change live mail settings'
jq '.[0].change.after.template[0].container[0].env[0].value="465"' "$work/preserved.json" >"$work/port.json"
expect_refused "$work/port.json" 'would change live mail settings'
jq 'del(.[0].change.after)' "$work/preserved.json" >"$work/deleted.json"
expect_refused "$work/deleted.json" 'would change a live container image on intelibill-dev-licensing-api'
jq '.env = [{name: "Identity__OutboxKey", secretRef: "identity-outbox-key"}] |
  .secrets[0].name = "identity-outbox-key"' "$MOCK_LIVE_SETTINGS" >"$work/live-outbox.json"
jq '.[0].change.before.name = "intelibill-dev-api"' "$work/preserved.json" >"$work/missing-outbox.json"
MOCK_LIVE_SETTINGS="$work/live-outbox.json" expect_refused "$work/missing-outbox.json" 'would change live mail settings'

jq '. + {external:true, allowInsecure:false, targetPort:4000,
  customDomains:[{name:"retail.example.org",bindingType:"SniEnabled",certificateId:"/managedCertificates/test"}]}' \
  "$MOCK_LIVE_SETTINGS" >"$work/web-live.json"
jq '.[0].change |= (.before.name = "intelibill-dev-web" | .actions = ["update"] |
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

jq '.env += [{name:"AdminMail__FromName",value:"InteliBill Provider Console"}]' "$MOCK_LIVE_SETTINGS" >"$work/live-label.json"
jq '.[0].change.after.template[0].container[0].env += [{name:"AdminMail__FromName",value:"Sankrav Retail Admin"}]' \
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
