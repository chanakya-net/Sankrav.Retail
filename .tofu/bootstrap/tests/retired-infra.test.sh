#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."

# No trust, role, or alias may refer to the retired identity. Its two existing
# inventory outputs are the only permitted references in these roots.
ruby <<'RUBY'
refs = []
Dir["**/*.{tf,tofu,tf.json,tofu.json}"].each do |path|
  File.foreach(path) do |line|
    next unless line.match?(/\b(?:infra_apply|id-retail-infra-dev|dev-infra)\b/)
    refs << [path, line.strip.gsub(/\s+/, " ")]
  end
end
expected = [
  ['bootstrap/identities.tf', 'resource "azurerm_user_assigned_identity" "infra_apply" {'],
  ['bootstrap/identities.tf', 'name = "id-retail-infra-dev"'],
  ['bootstrap/outputs.tf', 'value = azurerm_user_assigned_identity.infra_apply.client_id'],
  ['bootstrap/outputs.tf', 'infra_apply = azurerm_user_assigned_identity.infra_apply.principal_id'],
]
abort "Retired infrastructure identity must remain detached. Check bootstrap and Dev references." unless refs.sort == expected.sort
RUBY
