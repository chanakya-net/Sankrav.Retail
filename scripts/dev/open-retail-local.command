#!/bin/bash
# Launch an isolated local browser without changing machine DNS or certificate trust.
set -euo pipefail
umask 077
retail="${RETAIL_IDENTITY_DIR:-$HOME/.local/share/retail-private/identity}"
issuer="${IDENTITY_CERT_FILE:-$HOME/projects/sankrav.identity/Sankrav.Identity/.local-certs/accounts.sankrav.test.pem}"
browser="${RETAIL_BROWSER:-/Applications/Brave Browser.app/Contents/MacOS/Brave Browser}"
profile="${XDG_DATA_HOME:-$HOME/.local/share}/retail-private/browser"
mkdir -p "$profile"
public_key_pin() {
  openssl x509 -in "$1" -pubkey -noout | openssl pkey -pubin -outform DER | openssl dgst -sha256 -binary | openssl base64 -A
}
retail_pin=$(public_key_pin "$retail/tls.crt")
issuer_pin=$(public_key_pin "$issuer")
exec "$browser" --user-data-dir="$profile" --no-first-run --no-default-browser-check \
  --host-resolver-rules="MAP retail.sankrav.test 127.0.0.1, MAP accounts.sankrav.test 127.0.0.1" \
  --ignore-certificate-errors-spki-list="$retail_pin,$issuer_pin" \
  https://retail.sankrav.test:9443/login http://127.0.0.1:8125/
