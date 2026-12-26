locals {
  env           = "dev"
  database_name = "sankrav_retail"
}

data "azurerm_resource_group" "main" {
  name = var.resource_group_name
}

module "workload_identities" {
  source       = "../../modules/workload-identities"
  service_name = "retail"

  env                 = local.env
  resource_group_name = data.azurerm_resource_group.main.name
  location            = var.location
}

data "azurerm_client_config" "current" {}

module "key_vault" {
  source = "../../modules/key-vault"

  name                = var.key_vault_name
  resource_group_name = data.azurerm_resource_group.main.name
  location            = var.location
  tenant_id           = data.azurerm_client_config.current.tenant_id
  app_principal_id    = module.workload_identities.identities.app.principal_id

  secret_officer_object_ids = var.secret_officer_object_ids

  soft_delete_retention_days = 7
  purge_protection_enabled   = false
}
