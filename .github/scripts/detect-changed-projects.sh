#!/usr/bin/env bash
# Maps changed paths to the validation each project owns, so a change runs the
# tests of the projects it can affect and nothing else.
#
# Reads changed paths on stdin, one per line, and prints GitHub Actions outputs:
#
#   merchant_web=true|false
#   mobile_android=true|false
#   mobile_ios=true|false
#   mobile_checks=true|false
#   backend_suites=[{"name":"merchant","roots":"tests/sankrav-retail ..."}]
#   images=[{"name":"api","dockerfile":"...","tag":"sankrav-retail-api-pr"}]
#   release_images=[{"name":"api","dockerfile":"..."}]
#
# Run with --all to select everything (manual runs, or when the changed range
# cannot be determined).
#
set -euo pipefail

merchant_backend=false
merchant_web=false
hsn_finder=false
mobile_android=false
mobile_ios=false
mobile_checks=false
cluster_settings=false

select_mobile() {
  mobile_android=true
  mobile_ios=true
}

select_all() {
  merchant_backend=true
  merchant_web=true
  hsn_finder=true
}

# Native clients consume a subset of merchant features. Keep controller partials,
# request/response types and shared API setup in scope when adding an endpoint.
select_merchant_mobile_inputs() {
  case "$1" in
    Api/Controllers/*)
      case "${1#Api/Controllers/}" in
        AccountDeletionRequestsController* | AuthController* | EmailOwnershipController* | PhoneOwnershipController* | \
          BillingController* | CustomersController* | DashboardController* | ItemsController* | \
          ShopGstLookupController* | ShopsController* | SuppliersController*) select_mobile ;;
      esac
      ;;
    Application/Features/*)
      case "${1#Application/Features/}" in
        Auth/* | Billing/* | Customers/* | Dashboard/* | Items/* | Licensing/* | \
          Parties/* | Shops/* | Suppliers/*) select_mobile ;;
      esac
      ;;
    Application/Common/Errors/Errors.*.cs)
      case "${1##*/}" in
        Errors.Auth* | Errors.Billing* | Errors.Customer* | Errors.Dashboard* | Errors.Item* | Errors.Licen* | \
          Errors.Operation* | Errors.Party* | Errors.Phone* | Errors.Product* | Errors.RateLimit* | \
          Errors.Shop* | Errors.Supplier* | Errors.Trial* | Errors.User*) select_mobile ;;
      esac
      ;;
    Api/* | Application/Common/* | Domain/Common/GstStateCodes.cs | Domain/ReadModels/*) select_mobile ;;
  esac
}

classify() {
  local path="$1"

  case "${path}" in
    *.md | docs/* | */architecture_doc/*) return ;;
  esac

  case "${path}" in
    # The deployment workflow builds nothing; the contracts job checks it on every run.
    .github/workflows/deploy-dev.yml) return ;;
  esac

  # Mobile has its own gate. A shared input can select existing consumers below too.
  case "${path}" in
    # Web translations only affect mobile when a key mapped in src/mobile/web-strings.json changes;
    # mobile_checks runs check:mobile-assets to catch stale or missing generated native strings, and
    # regenerating those files under src/mobile/{android,ios}/* triggers the native builds.
    .gitignore | */.gitignore | src/frontend/sankrav-retail/public/assets/i18n/*) mobile_checks=true ;;
    src/mobile/android/* | scripts/quality/mobile/android/*) mobile_android=true ;;
    src/mobile/ios/* | scripts/quality/mobile/ios/*) mobile_ios=true ;;
    src/backend/sankrav-retail/Sankrav.Retail.*) select_merchant_mobile_inputs "${path#src/backend/sankrav-retail/Sankrav.Retail.}" ;;
    src/mobile/* | scripts/quality/mobile* | scripts/quality/scope.mjs | scripts/quality/web-packages.mjs | \
      .github/workflows/mobile.yml | .github/scripts/detect-changed-projects.sh | \
      .github/scripts/tests/detect-changed-projects.test.sh | .github/scripts/tests/workflow-contracts.test.sh | \
      src/backend/shared/* | \
      src/frontend/shared/ui/styles/tokens.css | src/frontend/shared/ui/src/theme/* | \
      src/frontend/shared/ui/fonts/* | src/frontend/sankrav-retail/public/icons/* | \
      src/frontend/package.json | src/frontend/bun.lock | \
      src/backend/tests/contracts/licensing/shop-trial-* | src/backend/tests/contracts/licensing/offline-permit-*)
      select_mobile
      ;;
    src/backend/tests/contracts/licensing/*) ;;
    src/backend/tests/contracts/*) select_mobile ;;
  esac

  case "${path}" in
    .github/workflows/build.yml | .github/scripts/* | \
      eng/* | src/docker/docker-compose.identity.yml | scripts/identity/* | \
      src/backend/NuGet.Config | src/backend/Directory.Build.props | src/backend/Directory.Packages.props | \
      src/backend/global.json | src/backend/sankrav-retail/Sankrav.Retail.slnx | \
      .dockerignore)
      select_all
      ;;
    .editorconfig | src/backend/Directory.Build.targets | scripts/quality/SourceSizeAnalyzer.cs)
      merchant_backend=true
      hsn_finder=true
      ;;
    src/backend/shared/* | scripts/db/* | scripts/dev/* | src/docker/*)
      merchant_backend=true
      ;;
    src/backend/sankrav-retail/* | src/backend/tests/sankrav-retail/* | src/backend/tests/release/*)
      merchant_backend=true
      ;;
    src/backend/tests/contracts/licensing/shop-trial-* | src/backend/tests/contracts/licensing/offline-permit-* | \
      src/backend/tests/contracts/licensing/shop-trading-authority-* | src/backend/tests/contracts/licensing/legacy-queue-*)
      merchant_backend=true
      merchant_web=true
      ;;
    src/backend/tests/contracts/licensing/*) ;;
    # Merchant backend unit tests and the merchant web specs both read these contracts.
    src/backend/tests/contracts/*)
      merchant_backend=true
      merchant_web=true
      ;;
    src/backend/tests/shared/*/*) ;;
    src/backend/tests/shared/*) merchant_backend=true ;;
    src/frontend/shared/* | src/frontend/package.json | src/frontend/bun.lock)
      merchant_web=true
      ;;
    src/frontend/sankrav-retail/*)
      merchant_web=true
      ;;
    src/backend/hsn-finder-ai/* | src/backend/tests/hsn-finder-ai/*)
      hsn_finder=true
      ;;
    # A release takes the cluster settings and the images from one commit, so new settings need images too.
    deploy/k3s/*) cluster_settings=true ;;
  esac
}

if [ "${1:-}" = "--all" ]; then
  select_all
  select_mobile
else
  while IFS= read -r path || [ -n "${path}" ]; do
    [ -n "${path}" ] || continue
    classify "${path}"
  done
fi

if [ "$mobile_android" = true ] || [ "$mobile_ios" = true ]; then
  mobile_checks=true
fi

suites=()
if [ "$merchant_backend" = true ]; then
  suites+=('{"name":"merchant","roots":"tests/sankrav-retail"}')
fi
if [ "${hsn_finder}" = true ]; then
  suites+=('{"name":"hsn-finder","roots":"tests/hsn-finder-ai"}')
fi

images=()
release_images=()
merchant_release=false
if [ "$merchant_backend" = true ] || [ "$merchant_web" = true ] || [ "$hsn_finder" = true ] ||
  [ "$cluster_settings" = true ]; then
  merchant_release=true
fi
image() {
  local name="$1" dockerfile="$2" tag="$3" validate="$4" release="$5" package="${6:-$1}"
  if [ "$validate" = true ]; then
    images+=("{\"name\":\"$name\",\"dockerfile\":\"$dockerfile\",\"tag\":\"$tag\"}")
  fi
  if [ "$release" = true ]; then
    release_images+=("{\"name\":\"$package\",\"dockerfile\":\"$dockerfile\"}")
  fi
}
image api src/backend/sankrav-retail/Dockerfile sankrav-retail-api-pr "$merchant_backend" "$merchant_release"
image migrate src/backend/sankrav-retail/Dockerfile.migrate sankrav-retail-migrate-pr "$merchant_backend" "$merchant_release"
image web src/frontend/sankrav-retail/Dockerfile sankrav-retail-web-pr "$merchant_web" "$merchant_release"
image hsn-finder src/backend/hsn-finder-ai/Dockerfile sankrav-retail-hsn-finder-pr "$hsn_finder" "$merchant_release"

join() {
  local IFS=,
  printf '[%s]' "$*"
}

printf 'merchant_web=%s\n' "${merchant_web}"
printf 'mobile_android=%s\n' "${mobile_android}"
printf 'mobile_ios=%s\n' "${mobile_ios}"
printf 'mobile_checks=%s\n' "${mobile_checks}"
printf 'backend_suites=%s\n' "$(join "${suites[@]+"${suites[@]}"}")"
printf 'images=%s\n' "$(join "${images[@]+"${images[@]}"}")"
printf 'release_images=%s\n' "$(join "${release_images[@]+"${release_images[@]}"}")"
