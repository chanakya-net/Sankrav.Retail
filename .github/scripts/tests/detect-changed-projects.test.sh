#!/usr/bin/env bash
set -euo pipefail

script="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/detect-changed-projects.sh"

failures=0

# expect <description> <output key> <expected value> <changed paths...>
expect() {
  local description="$1" key="$2" expected="$3"
  shift 3
  local actual
  actual="$(printf '%s\n' "$@" | "${script}" | sed -n "s/^${key}=//p")"
  if [ "${actual}" != "${expected}" ]; then
    printf 'FAIL: %s\n  %s\n  expected: %s\n  actual:   %s\n' \
      "${description}" "${key}" "${expected}" "${actual}" >&2
    failures=$((failures + 1))
  fi
}

merchant_suite='{"name":"merchant","roots":"tests/sankrav-retail tests/shared"}'
licensing_first='{"name":"licensing-1","roots":"tests/licensing tests/shared","shard":"1/2"}'
licensing_second='{"name":"licensing-2","roots":"tests/licensing/integration","shard":"2/2"}'
licensing_suite="${licensing_first},${licensing_second}"
licensing_only_first='{"name":"licensing-1","roots":"tests/licensing","shard":"1/2"}'
licensing_only_suite="${licensing_only_first},${licensing_second}"
shared_suite='{"name":"shared","roots":"tests/shared"}'
hsn_suite='{"name":"hsn-finder","roots":"tests/hsn-finder-ai"}'
api_image='{"name":"api","dockerfile":"src/backend/sankrav-retail/Dockerfile","tag":"sankrav-retail-api-pr"}'
migrate_image='{"name":"migrate","dockerfile":"src/backend/sankrav-retail/Dockerfile.migrate","tag":"sankrav-retail-migrate-pr"}'
licensing_api_image='{"name":"licensing-api","dockerfile":"src/backend/licensing/Dockerfile","tag":"sankrav-retail-licensing-api-pr"}'
licensing_migrate_image='{"name":"licensing-migrate","dockerfile":"src/backend/licensing/Dockerfile.migrate","tag":"sankrav-retail-licensing-migrate-pr"}'
web_image='{"name":"web","dockerfile":"src/frontend/sankrav-retail/Dockerfile","tag":"sankrav-retail-web-pr"}'
admin_image='{"name":"admin-web","dockerfile":"src/frontend/licensing/Dockerfile","tag":"sankrav-retail-admin-web-pr"}'
hsn_image='{"name":"hsn-finder","dockerfile":"src/backend/hsn-finder-ai/Dockerfile","tag":"sankrav-retail-hsn-finder-pr"}'
merchant_and_licensing_suites="[${merchant_suite},${licensing_only_suite}]"
all_suites="[${merchant_suite},${licensing_only_suite},${hsn_suite}]"
all_images="[${api_image},${migrate_image},${licensing_api_image},${licensing_migrate_image},${web_image},${admin_image},${hsn_image}]"

# A merchant API change selects just the merchant backend among the servers.
merchant_change=src/backend/sankrav-retail/Sankrav.Retail.Api/Program.cs
expect 'merchant API' backend_suites "[${merchant_suite}]" "${merchant_change}"
expect 'merchant API' images "[${api_image},${migrate_image}]" "${merchant_change}"
expect 'merchant API' merchant_web false "${merchant_change}"
expect 'merchant API' admin_web false "${merchant_change}"
expect 'merchant tests' backend_suites "[${merchant_suite}]" \
  src/backend/tests/sankrav-retail/unit/Sankrav.Retail.Domain.Unit.Tests/SomeTests.cs
expect 'release fixture' backend_suites "[${merchant_suite}]" \
  src/backend/tests/release/Sankrav.Retail.Onboarding.Fixture/Program.cs
expect 'release fixture' images "[${api_image},${migrate_image}]" \
  src/backend/tests/release/Sankrav.Retail.Onboarding.Fixture/Program.cs

# A licensing change runs the licensing suite and nothing else.
licensing_change=src/backend/licensing/Sankrav.Retail.Admin.Api/Program.cs
expect 'licensing API' backend_suites "[${licensing_suite}]" "${licensing_change}"
expect 'licensing API' images "[${licensing_api_image},${licensing_migrate_image}]" "${licensing_change}"
expect 'licensing API' merchant_web false "${licensing_change}"
expect 'licensing API startup probe' licensing_backend true "${licensing_change}"
expect 'merchant API startup probe' licensing_backend false "${merchant_change}"
expect 'shared backend startup probe' licensing_backend true src/backend/shared/Sankrav.Retail.Shared.Web/SafeErrorFactory.cs
expect 'shared regression-only startup probe' licensing_backend false src/backend/tests/shared/SafeDiagnosticsConsumerRegressionTests/SomeTests.cs
expect 'admin web startup probe' licensing_backend false src/frontend/licensing/src/app/app.ts
for project in Domain Application Api; do
  expect "licensing ${project} unit tests" backend_suites "[${licensing_suite}]" \
    "src/backend/tests/licensing/unit/Sankrav.Retail.Admin.${project}.Unit.Tests/SomeTests.cs"
  expect "licensing ${project} unit tests" images "[${licensing_api_image},${licensing_migrate_image}]" \
    "src/backend/tests/licensing/unit/Sankrav.Retail.Admin.${project}.Unit.Tests/SomeTests.cs"
done
expect 'licensing contracts' backend_suites "[${licensing_suite}]" \
  src/backend/tests/contracts/licensing/billing-accounts-v1.json
expect 'merchant contracts' backend_suites "[${merchant_suite}]" \
  src/backend/tests/contracts/gst-outward-lines-v1.json
expect 'merchant contracts' merchant_web true src/backend/tests/contracts/offline-invoice-document-v3.json
expect 'merchant contracts' admin_web false src/backend/tests/contracts/offline-invoice-document-v3.json

# Mobile jobs are independent of image publication. Each runs the full transition suite.
android_change=src/mobile/android/app/src/main/java/com/sankrav/retail/MainActivity.kt
ios_change=src/mobile/ios/SankravRetail/App.swift
for native in "${android_change}" "${ios_change}"; do
  expect 'native code runs repository checks' mobile_checks true "$native"
  expect 'native code does not build backends' backend_suites '[]' "$native"
  expect 'native code does not build web apps' images '[]' "$native"
  expect 'native code cannot publish services' release_images '[]' "$native"
done
expect 'android selects itself' mobile_android true "$android_change"
expect 'android skips iOS' mobile_ios false "$android_change"
expect 'iOS selects itself' mobile_ios true "$ios_change"
expect 'iOS skips Android' mobile_android false "$ios_change"
expect 'ignore change selects repository checks' mobile_checks true .gitignore
expect 'nested ignore change selects repository checks' mobile_checks true src/mobile/ios/.gitignore
expect 'ignore change skips iOS' mobile_ios false .gitignore
expect 'ignore change skips Android' mobile_android false .gitignore
expect 'web i18n change selects repository checks' mobile_checks true src/frontend/sankrav-retail/public/assets/i18n/hi-IN.json
expect 'web i18n change skips iOS' mobile_ios false src/frontend/sankrav-retail/public/assets/i18n/hi-IN.json
expect 'web i18n change skips Android' mobile_android false src/frontend/sankrav-retail/public/assets/i18n/hi-IN.json
expect 'web i18n change still selects merchant web' merchant_web true src/frontend/sankrav-retail/public/assets/i18n/hi-IN.json
expect 'licensing private API skips mobile' mobile_checks false "$licensing_change"
expect 'unrelated licensing contracts' mobile_checks false src/backend/tests/contracts/licensing/refund-request-v1.json
retail=src/backend/sankrav-retail/Sankrav.Retail
for input in src/frontend/licensing/src/app/app.ts "$retail.Api/Controllers/TillsController.cs" \
  "$retail.Api/Controllers/SalesController.Offline.cs" "$retail.Application/Features/Tills/Commands/OpenPersonalTill.cs" \
  "$retail.Application/Common/Errors/Errors.Till.cs" "$retail.Domain/Common/Errors.Till.cs" \
  "$retail.Infrastructure/Migrations/Update.cs" src/backend/sankrav-retail/Dockerfile; do
  expect "$input skips native builds" mobile_checks false "$input"
done
expect 'till API still runs merchant backend' backend_suites "[${merchant_suite}]" "$retail.Api/Controllers/TillsController.cs"
expect 'till and web translations only need shared checks' mobile_android false \
  "$retail.Api/Controllers/TillsController.cs" src/frontend/sankrav-retail/public/assets/i18n/en-IN.json
for input in "$retail.Api/Controllers/BillingController.Status.cs" "$retail.Api/Controllers/ShopsController.Requests.cs" \
  "$retail.Application/Common/Errors/Errors.Auth.cs" \
  "$retail.Api/Controllers/ItemsController.cs" "$retail.Api/Controllers/EmailOwnershipController.cs" \
  "$retail.Application/Features/Dashboard/Queries/GetDashboard/GetDashboardQuery.cs" "$retail.Domain/Common/GstStateCodes.cs" \
  "$merchant_change" src/backend/shared/Sankrav.Retail.Shared.Web/SafeErrorFactory.cs \
  src/backend/tests/contracts/licensing/shop-trial-v1.json src/backend/tests/contracts/licensing/offline-permit-v1.json \
  src/backend/tests/contracts/licensing/offline-permit-delivery-v1.json src/backend/tests/contracts/quantity-units-v1.json \
  src/backend/tests/contracts/offline-invoice-arithmetic-v1.json src/backend/tests/contracts/mobile/onboarding-v1.json \
  src/frontend/shared/ui/styles/tokens.css \
  src/frontend/sankrav-retail/public/icons/install-icon-maskable.svg src/frontend/sankrav-retail/public/icons/icon-512x512.png \
  src/mobile/theme.json scripts/quality/mobile-assets.mjs \
  scripts/quality/mobile/security.mjs .github/workflows/mobile.yml .github/scripts/detect-changed-projects.sh; do
  expect "$input" mobile_android true "$input"
  expect "$input" mobile_ios true "$input"
  expect "$input" mobile_checks true "$input"
done
expect 'ignore rules and native changes combine' mobile_ios true "$ios_change" .gitignore
expect 'ignore rules do not add Android' mobile_android false "$ios_change" .gitignore
expect 'both platforms changed' mobile_ios true "$android_change" "$ios_change"
expect 'both platforms changed' mobile_android true "$android_change" "$ios_change"
expect 'brand tokens still select merchant web' merchant_web true src/frontend/shared/ui/styles/tokens.css
expect 'brand tokens still select admin web' admin_web true src/frontend/shared/ui/styles/tokens.css
expect 'receipt icon still selects web' merchant_web true src/frontend/sankrav-retail/public/icons/icon-512x512.png
expect 'unrelated web logo' mobile_checks false src/frontend/sankrav-retail/public/brand/symbol.svg
expect 'trial contracts retain licensing tests' backend_suites "[${licensing_suite}]" src/backend/tests/contracts/licensing/shop-trial-v1.json

expect 'linked observability capture' backend_suites "${merchant_and_licensing_suites}" \
  src/backend/tests/shared/CapturingSpans.cs
expect 'isolated licensing startup check' backend_suites "${all_suites}" \
  .github/scripts/test-licensing-startup-without-handlers.sh

# A web change runs that web app and no backend.
merchant_web_change=src/frontend/sankrav-retail/src/app/app.ts
expect 'merchant web' merchant_web true "${merchant_web_change}"
expect 'merchant web' admin_web false "${merchant_web_change}"
expect 'merchant web' backend_suites '[]' "${merchant_web_change}"
expect 'merchant web' images "[${web_image}]" "${merchant_web_change}"
admin_web_change=src/frontend/licensing/src/app/app.ts
expect 'admin web' admin_web true "${admin_web_change}"
expect 'admin web' merchant_web false "${admin_web_change}"
expect 'admin web' backend_suites '[]' "${admin_web_change}"
expect 'admin web' images "[${admin_image}]" "${admin_web_change}"

# Publication keeps the images for a service together. The HSN finder ships
# with the merchant stack.
merchant_release='[{"name":"api","dockerfile":"src/backend/sankrav-retail/Dockerfile"},'
merchant_release+='{"name":"migrate","dockerfile":"src/backend/sankrav-retail/Dockerfile.migrate"},'
merchant_release+='{"name":"web","dockerfile":"src/frontend/sankrav-retail/Dockerfile"},'
merchant_release+='{"name":"hsn-finder","dockerfile":"src/backend/hsn-finder-ai/Dockerfile"}]'
licensing_release='[{"name":"licensing-api","dockerfile":"src/backend/licensing/Dockerfile"},'
licensing_release+='{"name":"licensing-migrate","dockerfile":"src/backend/licensing/Dockerfile.migrate"},'
licensing_release+='{"name":"licensing-web","dockerfile":"src/frontend/licensing/Dockerfile"}]'
expect 'Merchant API publication' release_images "$merchant_release" "$merchant_change"
expect 'Merchant web publication' release_images "$merchant_release" "$merchant_web_change"
expect 'Licensing API publication' release_images "$licensing_release" "$licensing_change"
expect 'Licensing web publication' release_images "$licensing_release" "$admin_web_change"

# An HSN finder change runs its tests and validates its image.
hsn_change=src/backend/hsn-finder-ai/Sankrav.Retail.HsnFinder.Api/Program.cs
hsn_test_change=src/backend/tests/hsn-finder-ai/HsnFinder.Api.Tests/HsnEndpointTests.cs
expect 'HSN finder' images "[${hsn_image}]" "${hsn_change}"
expect 'HSN finder' backend_suites "[${hsn_suite}]" "${hsn_change}"
expect 'HSN finder' merchant_web false "${hsn_change}"
expect 'HSN finder tests' backend_suites "[${hsn_suite}]" "${hsn_test_change}"
expect 'HSN finder tests' images "[${hsn_image}]" "${hsn_test_change}"
expect 'HSN finder publication' release_images "$merchant_release" "$hsn_change"

# Shared code reaches every consumer.
expect 'shared backend library' backend_suites "${merchant_and_licensing_suites}" \
  src/backend/shared/Sankrav.Retail.Shared.Web/SafeErrorFactory.cs
expect 'shared backend library' merchant_web false \
  src/backend/shared/Sankrav.Retail.Shared.Web/SafeErrorFactory.cs
# The shared Wolverine setup runs in both API hosts, so both suites run and both API images are built.
shared_wolverine=src/backend/shared/Sankrav.Retail.Shared.Web/Messaging/WolverineHostExtensions.cs
expect 'shared Wolverine setup' backend_suites "${merchant_and_licensing_suites}" "${shared_wolverine}"
expect 'shared Wolverine setup' images \
  "[${api_image},${migrate_image},${licensing_api_image},${licensing_migrate_image}]" "${shared_wolverine}"
expect 'shared web package' merchant_web true src/frontend/shared/ui/src/index.ts
expect 'shared web package' admin_web true src/frontend/shared/ui/src/index.ts
expect 'shared web package' backend_suites '[]' src/frontend/shared/ui/src/index.ts
expect 'lockfile' images "[${web_image},${admin_image}]" src/frontend/bun.lock
expect 'local stack' backend_suites "${merchant_and_licensing_suites}" src/docker/docker-compose.yml
expect 'database scripts' backend_suites "${merchant_and_licensing_suites}" scripts/db/verify-tenant-policies.sql

# The consumer regression suites run alone only when nothing else is selected.
expect 'shared regressions' backend_suites "[${shared_suite}]" \
  src/backend/tests/shared/SafeDiagnosticsConsumerRegressionTests/SomeTests.cs
expect 'shared regressions' images '[]' \
  src/backend/tests/shared/SafeDiagnosticsConsumerRegressionTests/SomeTests.cs

# Test sources linked into both integration projects select both backend suites; consumer regression
# project files select only the shared suite.
for path in src/backend/tests/shared/RouteInventoryRows.cs src/backend/tests/shared/IntegrationTestRuntime.cs \
  src/backend/tests/shared/FastPasswordHashing.cs src/backend/tests/shared/TestSales.cs; do
  expect "${path}" backend_suites "${merchant_and_licensing_suites}" "${path}"
  expect "${path}" images "[${api_image},${migrate_image},${licensing_api_image},${licensing_migrate_image}]" "${path}"
  expect "${path}" merchant_web false "${path}"
done

# Repository-wide inputs select everything.
for path in .github/workflows/build.yml .github/scripts/detect-changed-projects.sh \
  eng/identity/SHA256SUMS src/docker/docker-compose.identity.yml scripts/identity/public.Caddyfile .dockerignore \
  src/backend/NuGet.Config src/backend/Directory.Build.props src/backend/Directory.Packages.props src/backend/global.json \
  src/backend/Sankrav.Retail.slnx; do
  expect "${path}" backend_suites "${all_suites}" "${path}"
  expect "${path}" images "${all_images}" "${path}"
  expect "${path}" merchant_web true "${path}"
  expect "${path}" admin_web true "${path}"
done

# Documentation selects nothing, wherever it lives.
for path in README.md docs/licensing-rollout.md src/backend/sankrav-retail/README.md src/mobile/PLAN.md \
  src/mobile/architecture_doc/architecture.md src/mobile/ios/README.md src/mobile/android/README.md \
  src/frontend/sankrav-retail/architecture_doc/architecture.md \
  .tofu/architecture_doc/architecture.md; do
  expect "${path}" backend_suites '[]' "${path}"
  expect "${path}" images '[]' "${path}"
  expect "${path}" merchant_web false "${path}"
  expect "${path}" admin_web false "${path}"
  expect "${path}" licensing_backend false "${path}"
  expect "${path}" mobile_checks false "${path}"
done

# The deployment workflow builds nothing; the contracts job still checks it.
expect 'deployment workflow' backend_suites '[]' .github/workflows/deploy-dev.yml
expect 'deployment workflow' images '[]' .github/workflows/deploy-dev.yml

# Projects with their own workflows select nothing here.
expect 'barcode service' backend_suites '[]' src/backend/barcode-master-api/BarcodeAPI.Api/Program.cs

# Mixed changes are the union of their parts.
expect 'merchant API and web' backend_suites "[${merchant_suite}]" \
  "${merchant_change}" "${merchant_web_change}" README.md
expect 'merchant API and web' images "[${api_image},${migrate_image},${web_image}]" \
  "${merchant_change}" "${merchant_web_change}" README.md
expect 'merchant and licensing backends' backend_suites "${merchant_and_licensing_suites}" \
  "${merchant_change}" "${licensing_change}"
expect 'merchant and HSN finder backends' backend_suites "[${merchant_suite},${hsn_suite}]" \
  "${merchant_change}" "${hsn_change}"

for path in .editorconfig src/backend/Directory.Build.targets scripts/quality/SourceSizeAnalyzer.cs; do
  expect "${path}" backend_suites "${all_suites}" "${path}"
  expect "${path}" merchant_web false "${path}"
  expect "${path}" admin_web false "${path}"
done

# --all ignores the changed paths.
all_outputs="$("${script}" --all </dev/null)"
for line in "backend_suites=${all_suites}" "images=${all_images}" merchant_web=true admin_web=true licensing_backend=true \
  mobile_checks=true mobile_android=true mobile_ios=true; do
  if ! grep -Fqx -- "${line}" <<<"${all_outputs}"; then
    printf 'FAIL: --all\n  missing: %s\n' "${line}" >&2
    failures=$((failures + 1))
  fi
done

# No changed paths at all is valid and selects nothing.
empty_outputs="$("${script}" </dev/null)"
for line in 'backend_suites=[]' 'images=[]' 'release_images=[]' merchant_web=false admin_web=false licensing_backend=false \
  mobile_checks=false mobile_android=false mobile_ios=false; do
  if ! grep -Fqx -- "${line}" <<<"${empty_outputs}"; then
    printf 'FAIL: no changes\n  missing: %s\n' "${line}" >&2
    failures=$((failures + 1))
  fi
done

if [ "${failures}" -gt 0 ]; then
  printf '%d change-detection expectation(s) failed.\n' "${failures}" >&2
  exit 1
fi

echo 'Change detection passed.'
