mock_provider "azapi" {}

mock_provider "azurerm" {}

variables {
  subscription_id     = "00000000-0000-0000-0000-000000000001"
  resource_group_name = "Sankrav-dev-Retail"
  key_vault_name      = "kv-sankrav-retail-dev"
}

override_data {
  target = data.azurerm_resource_group.main
  values = {
    id       = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail"
    location = "centralindia"
  }
}

override_data {
  target = data.azurerm_client_config.current
  values = {
    tenant_id = "00000000-0000-0000-0000-000000000002"
  }
}

override_data {
  target = data.azurerm_role_definition.audit_writer
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000001/providers/Microsoft.Authorization/roleDefinitions/00000000-0000-0000-0000-000000000015"
  }
}

override_data {
  target = data.azurerm_role_definition.audit_table_rotator
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000001/providers/Microsoft.Authorization/roleDefinitions/00000000-0000-0000-0000-000000000016"
  }
}

override_module {
  target = module.workload_identities
  outputs = {
    identities = {
      app = {
        id           = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-retail-api-dev"
        name         = "id-retail-api-dev"
        client_id    = "00000000-0000-0000-0000-000000000005"
        principal_id = "00000000-0000-0000-0000-000000000006"
      }
      migrator = {
        id           = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-retail-migrator-dev"
        name         = "id-retail-migrator-dev"
        client_id    = "00000000-0000-0000-0000-000000000007"
        principal_id = "00000000-0000-0000-0000-000000000008"
      }
    }
  }
}

override_module {
  target = module.key_vault
  outputs = {
    name                       = "kv-sankrav-retail-dev"
    id                         = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.KeyVault/vaults/kv-sankrav-retail-dev"
    vault_uri                  = "https://kv-sankrav-retail-dev.vault.azure.net/"
    jwt_signing_key_id         = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/jwt-signing-key"
    jwt_validation_public_keys = { "version1" = "merchant-public-pem" }
  }
}

override_resource {
  target = azapi_resource.retail_key_ring_account
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.Storage/storageAccounts/stsankravretailkeys"
  }
}

override_resource {
  target = azapi_resource.tenant_files_storage
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.Storage/storageAccounts/stsankravretailfiles"
  }
}

override_resource {
  target = azapi_resource.audit_storage
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.Storage/storageAccounts/stsankravretailaudit"
  }
}

override_resource {
  target = azapi_resource.audit_container
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.Storage/storageAccounts/stsankravretailaudit/blobServices/default/containers/audit"
  }
}

override_resource {
  target = azurerm_user_assigned_identity.audit_rotator
  values = {
    id           = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-retail-audit-dev"
    client_id    = "00000000-0000-0000-0000-000000000017"
    principal_id = "00000000-0000-0000-0000-000000000018"
  }
}

override_resource {
  target = azurerm_user_assigned_identity.hsn_finder
  values = {
    id           = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-retail-hsn-dev"
    principal_id = "00000000-0000-0000-0000-000000000014"
  }
}

run "keeps_the_database_vault_and_key_share" {
  command = plan

  assert {
    condition = (
      output.identities.app.name == "id-retail-api-dev" &&
      output.identities.migrator.name == "id-retail-migrator-dev" &&
      output.key_vault.name == "kv-sankrav-retail-dev"
    )
    error_message = "Dev must publish its app identities and vault."
  }

  assert {
    condition = output.postgres == {
      server_name = "psql-sankrav-common-dev"
      fqdn        = "psql-sankrav-common-dev.postgres.database.azure.com"
      database    = "sankrav_retail"
      logins = {
        retail_app      = "00000000-0000-0000-0000-000000000006"
        retail_migrator = "00000000-0000-0000-0000-000000000008"
      }
    }
    error_message = "Retail must target only its own Common database."
  }

  assert {
    condition = (
      azapi_resource.retail_key_ring_account.name == "stsankravretailkeys" &&
      azapi_resource.retail_key_ring_account.body.properties.allowSharedKeyAccess == false &&
      azurerm_storage_share.retail_keys.name == "retail-keys" &&
      azurerm_storage_share.retail_keys.storage_account_id == azapi_resource.retail_key_ring_account.id
    )
    error_message = "The former key share must stay until it is removed on purpose."
  }

  assert {
    condition     = length(azurerm_monitor_action_group.retail) == 0
    error_message = "Without an address there must be no action group."
  }
}

run "manages_no_hosting" {
  command = plan

  assert {
    condition = alltrue([
      for name in setunion(fileset(path.root, "*.tf"), fileset(path.root, "../../modules/*/*.tf")) :
      !can(regex("(?i)microsoft\\.app/|azurerm_container_app", file("${path.root}/${name}")))
    ])
    error_message = "The apps run on the cluster. deploy/k3s holds their settings."
  }
}

run "alert_address_creates_the_action_group" {
  command = plan

  variables {
    alert_email = "ops@example.org"
  }

  assert {
    condition     = azurerm_monitor_action_group.retail[0].name == "ag-sankrav-retail-dev"
    error_message = "An address must create the action group."
  }
}

run "hsn_finder_reads_only_its_own_secrets" {
  command = plan

  assert {
    condition = (
      toset(keys(azurerm_role_assignment.hsn_finder_secret)) == toset([
        "hsn-ai-endpoint",
        "hsn-ai-api-key",
        "hsn-ai-model",
        "hsn-gst-indiacos-api-key",
        "hsn-gst-gstinapi-api-key",
        "hsn-service-api-key",
      ]) &&
      alltrue([
        for name, assignment in azurerm_role_assignment.hsn_finder_secret :
        assignment.scope == "${module.key_vault.id}/secrets/${name}" &&
        assignment.principal_id == azurerm_user_assigned_identity.hsn_finder.principal_id &&
        assignment.role_definition_name == "Key Vault Secrets User"
      ]) &&
      output.hsn_finder.identity == "id-retail-hsn-dev"
    )
    error_message = "The HSN identity may read only its named secrets."
  }
}

run "hsn_finder_direct_endpoint_and_model_need_no_secret" {
  command = plan

  variables {
    hsn_ai_endpoint = "https://api.openai.com/v1"
    hsn_ai_model    = "gpt-5-mini"
  }

  assert {
    condition = toset(keys(azurerm_role_assignment.hsn_finder_secret)) == toset([
      "hsn-ai-api-key",
      "hsn-gst-indiacos-api-key",
      "hsn-gst-gstinapi-api-key",
      "hsn-service-api-key",
    ])
    error_message = "A direct endpoint and model must not need vault access."
  }
}

run "hsn_finder_can_skip_secrets" {
  command = plan

  variables {
    enable_hsn_finder_secrets = false
  }

  assert {
    condition     = length(azurerm_role_assignment.hsn_finder_secret) == 0
    error_message = "Without HSN secrets there must be no access to them."
  }
}

run "tenant_files_storage_is_private_lifecycle_managed_and_scoped_to_merchant_api" {
  command = plan

  assert {
    condition = (
      azapi_resource.tenant_files_storage.name == "stsankravretailfiles" &&
      azapi_resource.tenant_files_storage.body.sku.name == "Standard_LRS" &&
      azapi_resource.tenant_files_storage.body.kind == "StorageV2" &&
      azapi_resource.tenant_files_storage.body.properties.supportsHttpsTrafficOnly == true &&
      azapi_resource.tenant_files_storage.body.properties.allowBlobPublicAccess == false &&
      azapi_resource.tenant_files_storage.body.properties.allowSharedKeyAccess == false &&
      azapi_resource.tenant_files_storage.body.properties.minimumTlsVersion == "TLS1_2" &&
      azapi_resource.tenant_files_container.name == "tenant-files" &&
      azapi_resource.tenant_files_container.parent_id == "${azapi_resource.tenant_files_storage.id}/blobServices/default" &&
      azapi_resource.tenant_files_container.body.properties.publicAccess == "None"
    )
    error_message = "Tenant files storage must be a private TLS 1.2 Standard_LRS StorageV2 account with shared keys disabled and a private ARM-managed tenant-files container."
  }

  assert {
    condition = (
      azapi_resource.tenant_files_lifecycle.name == "default" &&
      azapi_resource.tenant_files_lifecycle.parent_id == azapi_resource.tenant_files_storage.id &&
      length(azapi_resource.tenant_files_lifecycle.body.properties.policy.rules) == 2 &&
      {
        for rule in azapi_resource.tenant_files_lifecycle.body.properties.policy.rules :
        rule.name => {
          enabled   = rule.enabled
          type      = rule.type
          blobTypes = rule.definition.filters.blobTypes
          prefixes  = rule.definition.filters.prefixMatch
          days      = rule.definition.actions.baseBlob.delete.daysAfterCreationGreaterThan
        }
        } == {
        delete-expired-exports = {
          enabled   = true
          type      = "Lifecycle"
          blobTypes = ["blockBlob"]
          prefixes  = ["tenant-files/exports/"]
          days      = 8
        }
        delete-expired-tally-batches = {
          enabled   = true
          type      = "Lifecycle"
          blobTypes = ["blockBlob"]
          prefixes  = ["tenant-files/tally-batches/"]
          days      = 91
        }
      }
    )
    error_message = "Lifecycle policy must delete exports after 8 days and Tally batches after 91 days, with no auto-delete rule for gstr2b-imports/."
  }

  assert {
    condition = (
      azurerm_role_assignment.tenant_files_blob_contributor.scope == "${azapi_resource.tenant_files_storage.id}/blobServices/default/containers/tenant-files" &&
      azurerm_role_assignment.tenant_files_blob_contributor.role_definition_name == "Storage Blob Data Contributor" &&
      azurerm_role_assignment.tenant_files_blob_contributor.principal_id == module.workload_identities.identities.app.principal_id
    )
    error_message = "Only the Merchant API managed identity may hold container-scoped Storage Blob Data Contributor on tenant-files."
  }

  assert {
    condition = output.tenant_files_storage == {
      account_name   = "stsankravretailfiles"
      account_id     = azapi_resource.tenant_files_storage.id
      service_uri    = "https://stsankravretailfiles.blob.core.windows.net"
      container_name = "tenant-files"
    }
    error_message = "Dev must publish the tenant_files_storage output."
  }
}

run "rejects_invalid_tenant_files_storage_account_name" {
  command = plan

  variables {
    tenant_files_storage_account_name = "Sankrav.Retail-Files"
  }

  expect_failures = [var.tenant_files_storage_account_name]
}

run "audit_storage_is_private_worm_unlocked_and_least_privilege" {
  command = plan

  assert {
    condition = !can(regex(
      "(?m)^resource\\s+\"azapi_resource\"\\s+\"audit_container_immutability\"",
      file("${path.root}/audit-storage.tf"),
    ))
    error_message = "The Dev audit retention policy must update Azure's default policy endpoint."
  }

  assert {
    condition = (
      azapi_resource.audit_storage.name == "stsankravretailaudit" &&
      azapi_resource.audit_storage.location == "centralindia" &&
      azapi_resource.audit_storage.body.sku.name == "Standard_LRS" &&
      azapi_resource.audit_storage.body.kind == "StorageV2" &&
      azapi_resource.audit_storage.body.properties.supportsHttpsTrafficOnly == true &&
      azapi_resource.audit_storage.body.properties.allowBlobPublicAccess == false &&
      azapi_resource.audit_storage.body.properties.allowSharedKeyAccess == false &&
      azapi_resource.audit_storage.body.properties.minimumTlsVersion == "TLS1_2" &&
      azapi_resource.audit_storage.body.properties.publicNetworkAccess == "Enabled" &&
      !can(azapi_resource.audit_storage.body.properties.networkAcls) &&
      azapi_resource.audit_container.name == "audit" &&
      azapi_resource.audit_container.parent_id == "${azapi_resource.audit_storage.id}/blobServices/default" &&
      azapi_resource.audit_container.body.properties.publicAccess == "None"
    )
    error_message = "Audit storage must be a centralindia StorageV2 account with TLS 1.2, shared keys and anonymous access off, no IP rules, and a private audit container."
  }

  assert {
    condition = (
      azapi_update_resource.audit_container_immutability.name == "default" &&
      azapi_update_resource.audit_container_immutability.parent_id == azapi_resource.audit_container.id &&
      azapi_update_resource.audit_container_immutability.body.properties.immutabilityPeriodSinceCreationInDays == 1 &&
      azapi_update_resource.audit_container_immutability.body.properties.allowProtectedAppendWrites == true &&
      !can(regex("(?m)^\\s*prevent_destroy\\s*=", file("${path.root}/audit-storage.tf"))) &&
      !can(regex("(?m)^\\s*resource\\s+\"azapi_resource_action\"", file("${path.root}/audit-storage.tf"))) &&
      !can(regex("immutabilityPolicies/[^\\s\"']+/lock", file("${path.root}/audit-storage.tf")))
    )
    error_message = "Dev audit container must configure an unlocked 1-day WORM policy with protected append writes, no lock resource, and no prevent_destroy."
  }

  assert {
    condition = (
      data.azurerm_role_definition.audit_writer.name == "Sankrav Retail Dev Audit Writer" &&
      data.azurerm_role_definition.audit_table_rotator.name == "Sankrav Retail Dev Audit Table Rotator" &&
      azurerm_role_assignment.audit_api_writer.scope == azapi_resource.audit_storage.id &&
      azurerm_role_assignment.audit_api_writer.role_definition_id == data.azurerm_role_definition.audit_writer.id &&
      azurerm_role_assignment.audit_api_writer.principal_id == module.workload_identities.identities.app.principal_id &&
      azurerm_role_assignment.audit_table_rotator.scope == azapi_resource.audit_storage.id &&
      azurerm_role_assignment.audit_table_rotator.role_definition_id == data.azurerm_role_definition.audit_table_rotator.id &&
      azurerm_role_assignment.audit_table_rotator.principal_id == azurerm_user_assigned_identity.audit_rotator.principal_id &&
      !can(regex("role_definition_name\\s*=\\s*\"[^\"]*(Contributor|Storage (Blob|Table) Data|Owner)[^\"]*\"", file("${path.root}/audit-storage.tf")))
    )
    error_message = "Audit account must use only the two bootstrap custom roles (no built-in Contributor/Storage Data roles)."
  }

  assert {
    condition = (
      toset(regexall("\"Microsoft\\.Storage/[^\"]+\"", file("${path.root}/../../bootstrap/audit-roles.tf"))) == toset([
        "\"Microsoft.Storage/storageAccounts/blobServices/containers/blobs/read\"",
        "\"Microsoft.Storage/storageAccounts/blobServices/containers/blobs/add/action\"",
        "\"Microsoft.Storage/storageAccounts/tableServices/tables/entities/read\"",
        "\"Microsoft.Storage/storageAccounts/tableServices/tables/entities/add/action\"",
        "\"Microsoft.Storage/storageAccounts/tableServices/tables/read\"",
        "\"Microsoft.Storage/storageAccounts/tableServices/tables/write\"",
        "\"Microsoft.Storage/storageAccounts/tableServices/tables/delete\"",
      ]) &&
      !can(regex("\"[^\"]*(blobs|entities)/(delete|write|update/action)[^\"]*\"", file("${path.root}/../../bootstrap/audit-roles.tf"))) &&
      can(regex("resource \"azurerm_role_definition\" \"audit_writer\"[\\s\\S]*?data_actions = \\[", file("${path.root}/../../bootstrap/audit-roles.tf"))) &&
      can(regex("resource \"azurerm_role_definition\" \"audit_table_rotator\"[\\s\\S]*?data_actions\\s*=\\s*\\[\\]", file("${path.root}/../../bootstrap/audit-roles.tf")))
    )
    error_message = "Bootstrap audit_writer role must grant only read and add/action (never delete, write, or update), and audit_table_rotator must manage tables via Actions only."
  }

  assert {
    condition = output.audit_storage == {
      account_name      = "stsankravretailaudit"
      account_id        = azapi_resource.audit_storage.id
      blob_service_uri  = "https://stsankravretailaudit.blob.core.windows.net"
      table_service_uri = "https://stsankravretailaudit.table.core.windows.net"
      container_name    = "audit"
      table_name_prefix = "audit"
      retention_days    = 1
      rotator_identity  = "id-retail-audit-dev"
    }
    error_message = "Dev must publish the audit_storage output."
  }
}

run "rejects_invalid_audit_storage_account_name" {
  command = plan

  variables {
    audit_storage_account_name = "Sankrav.Retail-Audit"
  }

  expect_failures = [var.audit_storage_account_name]
}

run "rejects_invalid_audit_storage_replication" {
  command = plan

  variables {
    audit_storage_replication = "Premium_LRS"
  }

  expect_failures = [var.audit_storage_replication]
}

run "rejects_audit_retention_days_below_minimum" {
  command = plan

  variables {
    audit_retention_days = 0
  }

  expect_failures = [var.audit_retention_days]
}

run "rejects_audit_retention_days_above_maximum" {
  command = plan

  variables {
    audit_retention_days = 3651
  }

  expect_failures = [var.audit_retention_days]
}

run "reject_foreign_group" {
  command = plan
  variables {
    resource_group_name = "Sankrav-dev-Common"
  }
  expect_failures = [var.resource_group_name]
}
