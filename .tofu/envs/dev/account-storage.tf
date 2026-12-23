resource "azapi_resource" "retail_key_ring_account" {
  type      = "Microsoft.Storage/storageAccounts@2025-08-01"
  name      = "stsankravretailkeys"
  parent_id = data.azurerm_resource_group.main.id
  location  = var.location
  tags      = { Environment = local.env, Purpose = "retail-data-protection" }

  body = {
    sku  = { name = "Standard_LRS" }
    kind = "StorageV2"
    properties = {
      supportsHttpsTrafficOnly = true
      allowBlobPublicAccess    = false
      allowSharedKeyAccess     = false
      minimumTlsVersion        = "TLS1_2"
      azureFilesIdentityBasedAuthentication = {
        directoryServiceOptions = "None"
        smbOAuthSettings        = { isSmbOAuthEnabled = true }
      }
    }
  }
}

resource "azurerm_storage_share" "retail_keys" {
  name               = "retail-keys"
  storage_account_id = azapi_resource.retail_key_ring_account.id
  enabled_protocol   = "SMB"
  quota              = 1
}

resource "azurerm_role_assignment" "retail_keys_smb" {
  scope                = azapi_resource.retail_key_ring_account.id
  role_definition_name = "Storage File Data SMB MI Admin"
  principal_id         = module.environment_infrastructure.environment_principal_id
}

resource "azapi_resource" "retail_keys_mount" {
  type                      = "Microsoft.App/managedEnvironments/storages@2026-03-02-preview"
  name                      = "retail-keys"
  parent_id                 = module.environment_infrastructure.environment_id
  schema_validation_enabled = false # The embedded schema lacks SMB managed identity.

  body = {
    properties = {
      azureFile = {
        accountName = azapi_resource.retail_key_ring_account.name
        shareName   = azurerm_storage_share.retail_keys.name
        accessMode  = "ReadWrite"
        identity    = "system"
      }
    }
  }

  depends_on = [azurerm_role_assignment.retail_keys_smb]
}
