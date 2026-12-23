#!/usr/bin/env bash
set -euo pipefail

role_file="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)/role-assignments.tf"
actions="$(sed -n '/^[[:space:]]*actions = \[/,/^[[:space:]]*\]/p' "$role_file")"

grep -Fq '"Microsoft.App/jobs/write"' <<<"$actions"
if grep -Fq 'resource "azurerm_role_assignment" "deploy"' "$role_file"; then
  echo "The deployment identity must be assigned per workload." >&2
  exit 1
fi
for action in Microsoft.App/containerApps/delete Microsoft.App/jobs/delete listSecrets; do
  if grep -Fiq "$action" <<<"$actions"; then
    echo "Unexpected deployment permission $action" >&2
    exit 1
  fi
done
