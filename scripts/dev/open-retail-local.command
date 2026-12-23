#!/bin/bash
# Launch an isolated local browser without changing machine DNS or certificate trust.
set -euo pipefail
umask 077
retail="${RETAIL_IDENTITY_DIR:?Set RETAIL_IDENTITY_DIR to the private retail-kit directory}"
issuer_port="${IDENTITY_HTTPS_PORT:-28443}"
mail_port="${IDENTITY_MAIL_PORT:-28125}"
[[ "$issuer_port" =~ ^[0-9]{1,5}$ && "$mail_port" =~ ^[0-9]{1,5}$ ]]
issuer="${IDENTITY_CERT_FILE:?Set IDENTITY_CERT_FILE to the public issuer certificate}"
browser="${RETAIL_BROWSER:-/Applications/Brave Browser.app/Contents/MacOS/Brave Browser}"
profile="${XDG_DATA_HOME:-$HOME/.local/share}/retail-private/browser"
mkdir -p "$profile"
public_key_pin() {
  openssl x509 -in "$1" -pubkey -noout | openssl pkey -pubin -outform DER | openssl dgst -sha256 -binary | openssl base64 -A
}
retail_pin=$(public_key_pin "$retail/retail.sankrav.test.pem")
issuer_pin=$(public_key_pin "$issuer")
exec "$browser" --user-data-dir="$profile" --no-first-run --no-default-browser-check \
  --host-resolver-rules="MAP retail.sankrav.test 127.0.0.1, MAP accounts.sankrav.test:8443 127.0.0.1:$issuer_port" \
  --ignore-certificate-errors-spki-list="$retail_pin,$issuer_pin" \
  https://retail.sankrav.test/login "http://127.0.0.1:$mail_port/"
