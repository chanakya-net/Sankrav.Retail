#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
tofu fmt -recursive -check
# Never pick up local backend metadata, credentials, state, plans or real variable files.
tmp="$(mktemp -d)"
trap 'rm -rf -- "$tmp"' EXIT
for input in bootstrap envs/dev modules/*; do
  [[ -d "$input" ]] || continue
  mkdir -p "$tmp/$input"
  for file in "$input"/*.tf "$input"/.terraform.lock.hcl "$input"/tests; do
    if [[ -e "$file" ]]; then cp -R "$file" "$tmp/$input/"; fi
  done
done
for name in $(compgen -A variable TF_VAR_); do unset "$name"; done
for root in bootstrap modules/environment-infrastructure envs/dev; do
  tofu -chdir="$tmp/$root" init -backend=false -input=false -lockfile=readonly
  tofu -chdir="$tmp/$root" validate
  if [[ "$root" != bootstrap ]]; then tofu -chdir="$tmp/$root" test; fi
done
bash bootstrap/tests/deploy-role.test.sh
bash bootstrap/tests/infra-apply-key-vault-role.test.sh
bash scripts/tests/guard-dev-live-settings.test.sh
