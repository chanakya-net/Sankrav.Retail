# Merchant audit trail storage: WORM Blob archive (permanent system of record)
# and 7-day Azure Table search index.
#
# Kept in var.location (centralindia), beside the apps, with publicNetworkAccess
# enabled and no IP network rules (Change 4): Azure Storage ignores IP network
# rules for requests originating from the same Azure region, and the cluster has
# no private endpoint. Access relies solely on Entra ID and the least-privilege
# custom roles defined in .tofu/bootstrap/audit-roles.tf; shared keys and
# anonymous blob access are disabled. The job in deploy/k3s/audit.yaml makes the
# daily search tables ahead of time and deletes those older than 8 days (7-day
# search window + 1-day grace).
#
# Dev has no prevent_destroy and leaves the WORM immutability policy unlocked
# with a 1-day retention so Dev stays rebuildable (Change 5). Locking the WORM
# policy is a manual production runbook step only, never managed by OpenTofu.
locals {
  audit_container_name = "audit"
  audit_table_prefix   = "audit"
  audit_blob_uri       = "https://${azapi_resource.audit_storage.name}.blob.core.windows.net"
  audit_table_uri      = "https://${azapi_resource.audit_storage.name}.table.core.windows.net"
}

resource "azapi_resource" "audit_storage" {
  type      = "Microsoft.Storage/storageAccounts@2025-08-01"
  name      = var.audit_storage_account_name
  parent_id = data.azurerm_resource_group.main.id
  location  = var.location
  tags      = { Environment = local.env, Purpose = "merchant-audit-trail" }

  body = {
    sku  = { name = var.audit_storage_replication }
    kind = "StorageV2"
    properties = {
      supportsHttpsTrafficOnly = true
      allowBlobPublicAccess    = false
      allowSharedKeyAccess     = false
      minimumTlsVersion        = "TLS1_2"
      publicNetworkAccess      = "Enabled"
    }
  }
}

resource "azapi_resource" "audit_container" {
  type      = "Microsoft.Storage/storageAccounts/blobServices/containers@2025-08-01"
  name      = local.audit_container_name
  parent_id = "${azapi_resource.audit_storage.id}/blobServices/default"

  body = {
    properties = {
      publicAccess = "None"
    }
  }
}

# Keep the policy if an earlier state tracked it at the original address.
removed {
  from = azapi_resource.audit_container_immutability

  lifecycle {
    destroy = false
  }
}

# Azure returns the default policy even when it is inactive, so update it in place.
# Intentionally unlocked here (no lock resource): a locked immutability policy
# can never be shortened or deleted and would block rebuilding Dev. Locking is a
# manual production runbook step only (see .tofu/README.md).
resource "azapi_update_resource" "audit_container_immutability" {
  type      = "Microsoft.Storage/storageAccounts/blobServices/containers/immutabilityPolicies@2025-08-01"
  name      = "default"
  parent_id = azapi_resource.audit_container.id

  body = {
    properties = {
      immutabilityPeriodSinceCreationInDays = var.audit_retention_days
      allowProtectedAppendWrites            = true
    }
  }
}

data "azurerm_role_definition" "audit_writer" {
  name  = "Sankrav Retail Dev Audit Writer"
  scope = data.azurerm_resource_group.main.id
}

data "azurerm_role_definition" "audit_table_rotator" {
  name  = "Sankrav Retail Dev Audit Table Rotator"
  scope = data.azurerm_resource_group.main.id
}

resource "azurerm_user_assigned_identity" "audit_rotator" {
  name                = "id-retail-audit-${local.env}"
  resource_group_name = data.azurerm_resource_group.main.name
  location            = var.location
}

resource "azurerm_role_assignment" "audit_api_writer" {
  scope              = azapi_resource.audit_storage.id
  role_definition_id = data.azurerm_role_definition.audit_writer.id
  principal_id       = module.workload_identities.identities.app.principal_id
}

resource "azurerm_role_assignment" "audit_table_rotator" {
  scope              = azapi_resource.audit_storage.id
  role_definition_id = data.azurerm_role_definition.audit_table_rotator.id
  principal_id       = azurerm_user_assigned_identity.audit_rotator.principal_id
}
