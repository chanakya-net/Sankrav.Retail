# Lets Retail's apps on the k3s cluster use their existing Azure identities. The owner applies this, because whoever may change
# these rules can act as any app. Neither the release nor the infrastructure pipeline applies this folder.
locals {
  # Identity => service account, as NAMESPACE:NAME. The HSN finder uses no Azure service, and Web never had an identity.
  cluster_accounts = {
    api      = "retail:api"
    audit    = "retail:audit"
    migrator = "retail-ops:migrate"
  }
  cluster_trust = merge(
    { for app, account in local.cluster_accounts : app => {
      identity_id = data.azurerm_user_assigned_identity.app[app].id
      account     = account
    } },
    { secrets = { identity_id = azurerm_user_assigned_identity.cluster_secrets.id, account = "retail:secret-sync" } },
  )

  # External Secrets copies only these into the cluster. The key that signs sessions never leaves the vault.
  cluster_secrets = [
    "hsn-ai-api-key", "hsn-ai-endpoint", "hsn-ai-model", "hsn-gst-gstinapi-api-key", "hsn-gst-indiacos-api-key",
    "hsn-service-api-key", "new-relic-api-key", "retail-publisher-client-certificate", "retail-publisher-client-private-key",
  ]
}

data "azurerm_user_assigned_identity" "app" {
  for_each = local.cluster_accounts

  name                = "id-retail-${each.key}-dev"
  resource_group_name = azurerm_resource_group.shared.name
}

data "azurerm_key_vault" "retail" {
  name                = "kv-sankrav-retail-dev"
  resource_group_name = azurerm_resource_group.shared.name
}

resource "azurerm_user_assigned_identity" "cluster_secrets" {
  name                = "id-retail-cluster-secrets-dev"
  resource_group_name = azurerm_resource_group.shared.name
  location            = var.location
}

resource "azurerm_role_assignment" "cluster_secrets" {
  for_each = toset(local.cluster_secrets)

  scope                = "${data.azurerm_key_vault.retail.id}/secrets/${each.value}"
  role_definition_name = "Key Vault Secrets User"
  principal_id         = azurerm_user_assigned_identity.cluster_secrets.principal_id
  principal_type       = "ServicePrincipal"
}

resource "azurerm_federated_identity_credential" "cluster" {
  for_each = local.cluster_trust

  name      = "k3s"
  parent_id = each.value.identity_id
  audience  = ["api://AzureADTokenExchange"]
  issuer    = "https://stsankravoidcdev.blob.core.windows.net/k3s"
  subject   = "system:serviceaccount:${each.value.account}"
}
