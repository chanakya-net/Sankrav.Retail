# The identity of the GST Info Finder, which the Merchant API calls, and its read access to exactly its own secrets.
# The secret values are entered in the Dev vault by hand. deploy/k3s/hsn-finder.yaml runs the service.
locals {
  hsn_ai_endpoint_direct = var.hsn_ai_endpoint != null && trimspace(var.hsn_ai_endpoint) != ""
  hsn_ai_model_direct    = var.hsn_ai_model != null && trimspace(var.hsn_ai_model) != ""

  hsn_finder_vault_secret_names = var.enable_hsn_finder_secrets ? concat(
    local.hsn_ai_endpoint_direct ? [] : ["hsn-ai-endpoint"],
    local.hsn_ai_model_direct ? [] : ["hsn-ai-model"],
    ["hsn-ai-api-key", "hsn-service-api-key", "hsn-gst-indiacos-api-key", "hsn-gst-gstinapi-api-key"],
  ) : []
}

resource "azurerm_user_assigned_identity" "hsn_finder" {
  name                = "id-retail-hsn-${local.env}"
  resource_group_name = data.azurerm_resource_group.main.name
  location            = var.location
}

resource "azurerm_role_assignment" "hsn_finder_secret" {
  for_each = toset(local.hsn_finder_vault_secret_names)

  scope                = "${module.key_vault.id}/secrets/${each.key}"
  role_definition_name = "Key Vault Secrets User"
  principal_id         = azurerm_user_assigned_identity.hsn_finder.principal_id
}

output "hsn_finder" {
  description = "Runtime identity of the HSN finder"
  value       = { identity = azurerm_user_assigned_identity.hsn_finder.name }
}
