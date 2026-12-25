output "identities" {
  description = "Runtime and migrator identities"
  value       = module.workload_identities.identities
}

output "key_vault" {
  description = "Vault name, base URI and signing key"
  value = {
    name               = module.key_vault.name
    id                 = module.key_vault.id
    vault_uri          = module.key_vault.vault_uri
    jwt_signing_key_id = module.key_vault.jwt_signing_key_id
  }
}

output "postgres" {
  description = "Hand these identities to the Common owner. Retail never manages the server."
  value = {
    server_name = local.database_server
    fqdn        = local.database_host
    database    = local.database_name
    logins = {
      retail_app      = module.workload_identities.identities.app.principal_id
      retail_migrator = module.workload_identities.identities.migrator.principal_id
    }
  }
}

output "tenant_files_storage" {
  description = "Dev private Azure Blob Storage account and container for merchant tenant files"
  value = {
    account_name   = azapi_resource.tenant_files_storage.name
    account_id     = azapi_resource.tenant_files_storage.id
    service_uri    = local.tenant_files_blob_uri
    container_name = local.tenant_files_container_name
  }
}

output "audit_storage" {
  description = "Dev Azure Storage account, WORM container and table rotator identity for the Merchant audit trail"
  value = {
    account_name      = azapi_resource.audit_storage.name
    account_id        = azapi_resource.audit_storage.id
    blob_service_uri  = local.audit_blob_uri
    table_service_uri = local.audit_table_uri
    container_name    = local.audit_container_name
    table_name_prefix = local.audit_table_prefix
    retention_days    = var.audit_retention_days
    rotator_identity  = azurerm_user_assigned_identity.audit_rotator.name
  }
}
