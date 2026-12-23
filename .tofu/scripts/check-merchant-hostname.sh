#!/usr/bin/env bash
# Called only for the merchant stack. Never send credentials to the public smoke endpoint.
set -euo pipefail

group="${1:?Expected the Dev resource group}"
host="${2:-}"
[[ -n "$host" ]] || exit 0

if [[ ${#host} -gt 253 || ! "$host" =~ ^retail(\.[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?)+\.[a-z]{2,63}$ ]]; then
  echo 'Expected a bare retail subdomain.' >&2
  exit 1
fi

receiver="retail-receiver.${host#retail.}"
domains="$(az containerapp show --resource-group "$group" --name ca-retail-web-dev --only-show-errors \
  --query properties.configuration.ingress.customDomains --output json)"
for domain in "$host" "$receiver"; do
  jq -e --arg host "$domain" 'any(.[]?; .name == $host and .bindingType == "SniEnabled" and
    ((.certificateId // "") | test("/managedCertificates/[^/]+$"; "i")))' <<<"$domains" >/dev/null ||
    { echo "Missing verified TLS binding for $domain." >&2; exit 1; }
done

# Publisher sends HEAD without following redirects. Require the actual callback and receiver handlers.
probe() {
  local result
  result="$(curl --head --silent --max-time 15 --retry 2 --output /dev/null --write-out '%{http_code}' "https://$1$2")"
  [[ "$result" == "$3" ]] || { echo "Unexpected status $result for $1$2." >&2; exit 1; }
}
probe "$host" /join 200
probe "$host" /auth/logout-callback 200
probe "$host" /api/identity/callback 204
probe "$receiver" / 404
for route in /internal/identity/events /internal/identity/backchannel-logout; do
  probe "$receiver" "$route" 204
  probe "$host" "$route" 404
done

for path in / /api/ping; do
  status="$(curl --silent --max-time 15 --retry 2 --output /dev/null --write-out '%{http_code}' "https://$host$path")"
  [[ "$status" == 200 ]] || { echo 'Merchant custom HTTPS check failed.' >&2; exit 1; }
done
