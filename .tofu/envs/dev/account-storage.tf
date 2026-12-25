# The key share of the former hosting. The cluster keeps these keys on its own disk, as deploy/k3s/README.md says.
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
