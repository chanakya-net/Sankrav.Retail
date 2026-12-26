locals {
  # The legacy plan and app identities share the Dev environment name.
  environments = toset(["dev"])
  state_layers = local.environments

  oidc_issuer   = "https://token.actions.githubusercontent.com"
  oidc_audience = ["api://AzureADTokenExchange"]
}

# The state reader trusts main only. Pull request checks run without Azure.
resource "azurerm_user_assigned_identity" "plan" {
  name                = "id-retail-plan-dev"
  resource_group_name = azurerm_resource_group.shared.name
  location            = var.location
}

resource "azurerm_federated_identity_credential" "plan_main_immutable" {
  name      = "gha-immutable-plan-main"
  parent_id = azurerm_user_assigned_identity.plan.id
  audience  = local.oidc_audience
  issuer    = local.oidc_issuer
  subject   = "${var.github_subject_prefix}:ref:refs/heads/main"
}

# Keep the retired identity for inventory. It must have no federation or role assignments.
resource "azurerm_user_assigned_identity" "infra_apply" {
  name                = "id-retail-infra-dev"
  resource_group_name = azurerm_resource_group.shared.name
  location            = var.location
}

# Application deployment uses resource-scoped grants assigned by the dev root.
resource "azurerm_user_assigned_identity" "deploy" {
  for_each            = local.environments
  name                = "id-retail-deploy-${each.key}"
  resource_group_name = azurerm_resource_group.shared.name
  location            = var.location
}

resource "azurerm_federated_identity_credential" "deploy_immutable" {
  for_each  = local.environments
  name      = "gha-immutable-deploy-${each.key}"
  parent_id = azurerm_user_assigned_identity.deploy[each.key].id
  audience  = local.oidc_audience
  issuer    = local.oidc_issuer
  subject   = "${var.github_subject_prefix}:environment:${each.key}"
}
