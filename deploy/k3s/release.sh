#!/bin/bash
# Changes Retail's apps on the cluster. release-k3s.yml runs it after approval.
#   release    Updates the database, then puts the HSN finder, API and Web of one build on the cluster, and then the audit job, which it
#              also runs once.
#   roll-back  Puts back the images and settings from before the last release. The database stays as it is.
#   start      Starts the version that ran last, after a stop.
#   stop-all   Removes all of them and waits until they are gone.
# If an app does not start, the versions that ran before come back, and an app that did not run before is removed again.
set -euo pipefail
cd "$(dirname "$0")"
# shellcheck source=SCRIPTDIR/release-lib.sh
source release-lib.sh

namespace=retail
all_apps=(hsn-finder api web)
also=(audit)
# shellcheck disable=SC2016 # envsubst needs the names, not the values.
settings='$AZURE_TENANT_ID $API_IMAGE $WEB_IMAGE $HSN_FINDER_IMAGE'

kind_of() {
  if [[ $1 == audit ]]; then echo cronjob; else echo deployment; fi
}

remove_audit() {
  kube delete cronjob audit --ignore-not-found --cascade=foreground --timeout=3m &&
    kube delete job audit-now --ignore-not-found --cascade=foreground --timeout=3m &&
    no_pods_left audit
}

stop_all() {
  if ! remove_audit; then
    echo "The audit job may still run. Look at its pods." >&2
    return 1
  fi
  stop web api hsn-finder
}

# Asks the cluster's own address, so that a mistake in DNS does not undo a good release.
expect() {
  local wanted=$1 host=$2 path=$3 address=${API_URL#https://} status=""
  shift 3
  for _ in {1..20}; do
    status=$(curl -sS "$@" --max-time 15 --output /dev/null --write-out '%{http_code}' \
      --resolve "$host:443:${address%:*}" "https://$host$path") || true
    if [[ $status == "$wanted" ]]; then
      return
    fi
    sleep "${PAUSE:-5}"
  done
  echo "https://$host$path answered $status instead of $wanted." >&2
  return 1
}

answers() {
  local path
  expect 200 retail.sankrav.com / || return 1
  expect 200 retail.sankrav.com /api/ping || return 1
  # Sends the visitor back to the sign-in page. Until the API has its sign-in settings from Identity's Publisher, it answers 503.
  expect 303 retail.sankrav.com /api/identity/callback || return 1
  for path in /internal/identity/events /internal/identity/backchannel-logout; do
    expect 204 retail-receiver.sankrav.com "$path" --head || return 1
    expect 404 retail.sankrav.com "$path" --head || return 1
  done
}

audit_succeeded() {
  local state
  for _ in {1..72}; do
    state=$(kube get job audit-now --output 'jsonpath={.status.conditions[?(@.status=="True")].type}') || return 1
    case $state in
      *Complete*) return ;;
      *Failed*) return 1 ;;
    esac
    sleep "${PAUSE:-5}"
  done
  return 1
}

# Runs the job once, so that a problem shows now and not tonight.
run_audit() {
  local audit
  audit=$(exists audit) || return 1
  # An earlier version may have none.
  if [[ -z $audit ]]; then
    return
  fi
  if ! {
    kube delete job audit-now --ignore-not-found --cascade=foreground --timeout=3m &&
      kube create job audit-now --from=cronjob/audit &&
      audit_succeeded
  }; then
    echo "The apps run, but the audit job failed. As the owner, run: kubectl logs job/audit-now --namespace retail" >&2
    return 1
  fi
}

case ${1:-} in
  release | roll-back | start)
    : "${AZURE_TENANT_ID:?}" "${API_URL:?}"
    dir=$(mktemp -d)
    trap 'rm -rf "$dir"' EXIT
    case $1 in
      release) release ;;
      roll-back) roll_back ;;
      start) start ;;
    esac
    run_audit
    ;;
  stop-all) stop_all ;;
  *)
    echo "Use: release.sh release | roll-back | start | stop-all" >&2
    exit 1
    ;;
esac
