# Control-plane and data-plane rights are separate in Azure, and both failure modes
# surface as a generic `AuthorizationFailed`. Contributor is explicitly denied
# `Microsoft.Authorization/roleAssignments/write`, and neither Reader nor Contributor
# grants blob *data* access. Every scope below is therefore granted explicitly.

# --- Plan: read-only --------------------------------------------------------
resource "azurerm_role_assignment" "plan_reader" {
  scope                = azurerm_resource_group.shared.id
  role_definition_name = "Reader"
  principal_id         = azurerm_user_assigned_identity.plan.principal_id
}

resource "azurerm_role_assignment" "plan_state" {
  for_each             = local.state_layers
  scope                = azurerm_storage_container.state[each.key].id
  role_definition_name = "Storage Blob Data Reader"
  principal_id         = azurerm_user_assigned_identity.plan.principal_id
}

# Public GHCR needs no registry role assignment: pushes use the job-scoped
# GITHUB_TOKEN and pulls are anonymous. If the registry decision is revisited,
# AcrPush belongs on the deploy identities and AcrPull on the app identity.
