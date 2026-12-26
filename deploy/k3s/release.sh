#!/bin/bash
# Changes Retail's apps on the cluster. release-k3s.yml runs it after approval. It never touches the database's structure.
#   release   Puts the HSN finder, API and Web of one commit on the cluster, then the audit job, which it also runs once.
#   stop-all  Removes all of them and waits until they are gone.
# If an app does not start, the versions that ran before come back, and an app that did not run before is removed again.
set -euo pipefail
cd "$(dirname "$0")"

kube() {
  kubectl --namespace retail "$@"
}

confirm_migration() {
  local migrated
  migrated=$(kube get namespace retail --output json | jq -r '.metadata.annotations["platform.sankrav.com/migrated"] // empty')
  # An older commit is fine too: its migrations are part of the newer one. That is how an earlier version is put back.
  if [[ -z $migrated ]] || ! git merge-base --is-ancestor "$COMMIT" "$migrated"; then
    echo "The migration of $COMMIT has not succeeded. Run it first with Deploy Platform Dev. Nothing was changed." >&2
    return 1
  fi
}

image_of() {
  jq -er --arg app "$1" '.[$app]' <<< "$IMAGES"
}

revision() {
  kube get deployment "$1" --ignore-not-found --output 'jsonpath={.metadata.annotations.deployment\.kubernetes\.io/revision}'
}

no_pods_left() {
  local app=$1 left
  kube wait pod --selector "platform.sankrav.com/app=$app" --for=delete --timeout=3m &&
    left=$(kube get pods --selector "platform.sankrav.com/app=$app" --output name) &&
    [[ -z $left ]]
}

remove() {
  kube delete deployment "$1" --ignore-not-found --cascade=foreground --timeout=3m && no_pods_left "$1"
}

remove_audit() {
  kube delete cronjob audit --ignore-not-found --cascade=foreground --timeout=3m &&
    kube delete job audit-now --ignore-not-found --cascade=foreground --timeout=3m &&
    no_pods_left audit
}

stop_all() {
  local app
  if ! remove_audit; then
    echo "The audit job may still run. Look at its pods." >&2
    return 1
  fi
  for app in web api hsn-finder; do
    if ! remove "$app"; then
      echo "$app may still run. Look at its pods before you start it anywhere else." >&2
      return 1
    fi
    echo "$app is gone."
  done
}

put_back() {
  local app incomplete=""
  for app in "$@"; do
    if [[ -z ${before[$app]} ]]; then
      remove "$app" || incomplete+=" $app"
    elif [[ $(revision "$app") != "${before[$app]}" ]]; then
      kube rollout undo "deployment/$app" --to-revision="${before[$app]}" &&
        kube rollout status "deployment/$app" --timeout=6m || incomplete+=" $app"
    fi
  done
  if [[ -n $incomplete ]]; then
    echo "Not put back:$incomplete. Look at their pods." >&2
  fi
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

deploy() {
  local app failed="" image name
  declare -gA before
  for app in "$@"; do
    image=$(image_of "$app")
    name=${app^^}
    export "${name//-/_}_IMAGE=$image"
    # shellcheck disable=SC2016 # envsubst needs the names, not the values.
    envsubst '$AZURE_TENANT_ID $API_IMAGE $WEB_IMAGE $HSN_FINDER_IMAGE' < "$app.yaml" > "$dir/$app.yaml"
    before[$app]=$(revision "$app")
  done

  # "kubectl rollout undo" leaves its own mark on what it put back, so a release has to claim these settings again.
  kube apply --server-side --force-conflicts --field-manager=release --filename "$dir" || failed="The cluster refused the new version."
  for app in "$@"; do
    [[ -n $failed ]] || kube rollout status "deployment/$app" --timeout=6m || failed="$app did not start."
  done
  [[ -n $failed ]] || answers || failed="Retail does not answer as expected."
  if [[ -n $failed ]]; then
    echo "$failed Going back to what ran before." >&2
    put_back "$@"
    return 1
  fi
  echo "Now running the images of $COMMIT: $*"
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
deploy_audit() {
  # shellcheck disable=SC2016 # envsubst needs the names, not the values.
  envsubst '$AZURE_TENANT_ID' < audit.yaml | kube apply --server-side --force-conflicts --field-manager=release --filename - &&
    kube delete job audit-now --ignore-not-found --cascade=foreground --timeout=3m &&
    kube create job audit-now --from=cronjob/audit &&
    audit_succeeded
}

release() {
  confirm_migration
  deploy hsn-finder api web
  if ! deploy_audit; then
    echo "The apps run, but the audit job failed. As the owner, run: kubectl logs job/audit-now --namespace retail" >&2
    return 1
  fi
}

case ${1:-} in
  release)
    : "${COMMIT:?}" "${IMAGES:?}" "${AZURE_TENANT_ID:?}" "${API_URL:?}"
    dir=$(mktemp -d)
    trap 'rm -rf "$dir"' EXIT
    release
    ;;
  stop-all) stop_all ;;
  *)
    echo "Use: release.sh release | stop-all" >&2
    exit 1
    ;;
esac
