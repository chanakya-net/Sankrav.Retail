mock_provider "azapi" {
  mock_data "azapi_resource_list" {
    defaults = { output = { apps = [] } }
  }
}

mock_provider "azurerm" {
}

variables {
  resource_group_name  = "Sankrav-dev-Retail"
  key_vault_name       = "kv-sankrav-retail-dev"
  enable_mail_delivery = false
  initial_images = {
    api        = "ghcr.io/chanakya-net/sankrav.retail/api@sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
    web        = "ghcr.io/chanakya-net/sankrav.retail/web@sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
    migrate    = "ghcr.io/chanakya-net/sankrav.retail/migrate@sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
    hsn-finder = "ghcr.io/chanakya-net/sankrav.retail/hsn-finder@sha256:aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
  }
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
  target = data.azurerm_user_assigned_identity.deploy
  values = {
    id           = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-retail-deploy-dev"
    principal_id = "00000000-0000-0000-0000-000000000003"
  }
}

override_data {
  target = data.azurerm_role_definition.container_app_deployer
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000001/providers/Microsoft.Authorization/roleDefinitions/00000000-0000-0000-0000-000000000004"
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
  target = module.environment_infrastructure.azurerm_container_app_environment.main
  values = {
    id             = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.App/managedEnvironments/cae-retail-dev"
    default_domain = "cae-retail-dev.centralindia.azurecontainerapps.io"
    identity = {
      principal_id = "00000000-0000-0000-0000-000000000013"
    }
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
  target = azurerm_container_app_job.audit_table_rotator
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.App/jobs/caj-retail-audit-dev"
  }
}

override_resource {
  target = module.environment_infrastructure.azurerm_container_app.api
  values = {
    id                    = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.App/containerApps/ca-retail-api-dev"
    outbound_ip_addresses = ["192.0.2.10"]
  }
}

override_resource {
  target = module.environment_infrastructure.azurerm_container_app.web
  values = {
    id                    = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.App/containerApps/ca-retail-web-dev"
    outbound_ip_addresses = ["192.0.2.11"]
  }
}

override_resource {
  target = module.environment_infrastructure.azurerm_container_app_job.migrate
  values = {
    id                    = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.App/jobs/caj-retail-migrate-dev"
    outbound_ip_addresses = ["192.0.2.12"]
  }
}

override_resource {
  target = azurerm_user_assigned_identity.hsn_finder
  values = {
    id           = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-retail-hsn-dev"
    principal_id = "00000000-0000-0000-0000-000000000014"
  }
}

override_resource {
  target = azurerm_container_app.hsn_finder
  values = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.App/containerApps/ca-retail-hsn-dev"
  }
}

run "preserves_deployed_images_on_infrastructure_plans" {
  command = plan

  variables {
    subscription_id = "00000000-0000-0000-0000-000000000001"
  }

  override_data {
    target = data.azapi_resource_list.dev_apps
    values = {
      output = {
        apps = [for name, image in {
          api = "merchant-api:deployed"
          web = "merchant-web:deployed"
          } : {
          name       = "ca-retail-${name}-dev"
          latest     = "${name}--1"
          ready      = "${name}--1"
          containers = [{ name = name == "api" ? "api" : "web", image = image }]
        }]
      }
    }
  }

  assert {
    condition = (
      module.environment_infrastructure.resolved_contract.application_images == {
        api = "merchant-api:deployed"
        web = "merchant-web:deployed"
      }
    )
    error_message = "Infrastructure must preserve live API and web images while retaining the migration job bootstrap image."
  }
}

run "rejects_an_existing_app_without_its_expected_container" {
  command = plan

  variables {
    subscription_id = "00000000-0000-0000-0000-000000000001"
  }

  override_data {
    target = data.azapi_resource_list.dev_apps
    values = {
      output = {
        apps = [{
          name       = "ca-retail-api-dev"
          latest     = "api--1"
          ready      = "api--1"
          containers = [{ name = "unexpected", image = "sidecar:deployed" }]
        }]
      }
    }
  }

  expect_failures = [data.azapi_resource_list.dev_apps]
}

run "rejects_a_pending_azure_revision" {
  command = plan

  variables {
    subscription_id = "00000000-0000-0000-0000-000000000001"
  }

  override_data {
    target = data.azapi_resource_list.dev_apps
    values = {
      output = {
        apps = [{
          name       = "ca-retail-api-dev"
          latest     = "api--2"
          ready      = "api--1"
          containers = [{ name = "api", image = "api:pending" }]
        }]
      }
    }
  }

  expect_failures = [data.azapi_resource_list.dev_apps]
}

run "owns_foundation_and_wires_dev_workloads" {
  command = plan

  variables {
    subscription_id               = "00000000-0000-0000-0000-000000000001"
    new_relic_api_key_secret_name = "new-relic-api-key"
  }

  assert {
    condition = (
      data.azurerm_resource_group.main.name == "Sankrav-dev-Retail" &&
      data.azurerm_user_assigned_identity.deploy.name == "id-retail-deploy-dev" &&
      data.azurerm_role_definition.container_app_deployer.name == "Sankrav Retail Dev Container App Deployer"
    )
    error_message = "Dev must discover its bootstrap resource group and deploy authority."
  }

  assert {
    condition = (
      local.env == "dev" &&
      local.database_name == "sankrav_retail"
    )
    error_message = "Dev must retain its explicit database name and immutable bootstrap image."
  }

  assert {
    condition = (
      output.postgres.server_name == "psql-sankrav-common-dev" &&
      output.postgres.database == "sankrav_retail" &&
      module.environment_infrastructure.resolved_contract.api.env != null
    )
    error_message = "Retail must target only its own Common database."
  }

  assert {
    condition     = output.container_apps.environment.name == module.environment_infrastructure.environment_name
    error_message = "The root environment output must come from the environment infrastructure module."
  }

  assert {
    condition     = output.container_apps.api.name == module.environment_infrastructure.api_name
    error_message = "The root API output must come from the environment infrastructure module."
  }

  assert {
    condition     = output.container_apps.web.name == module.environment_infrastructure.web_name
    error_message = "The root web output must come from the environment infrastructure module."
  }

  assert {
    condition     = output.container_apps.migration_job.name == module.environment_infrastructure.migration_job_name
    error_message = "The root migration job output must come from the environment infrastructure module."
  }

  assert {
    condition = (
      output.container_apps.environment.name == "cae-sankrav-retail-dev" &&
      output.container_apps.api.name == "ca-retail-api-dev" &&
      output.container_apps.web.name == "ca-retail-web-dev" &&
      output.container_apps.migration_job.name == "caj-retail-migrate-dev"
    )
    error_message = "Dev must publish the environment-specific workload resources."
  }

  assert {
    condition     = output.container_apps.outbound_ip_addresses == module.environment_infrastructure.outbound_ip_addresses
    error_message = "The root must publish the module's complete outbound address set."
  }

  assert {
    condition     = output.container_apps.outbound_ip_addresses == toset(["192.0.2.10", "192.0.2.11", "192.0.2.12"])
    error_message = "The root must preserve the API, web, and migration job outbound address union."
  }

  assert {
    condition     = output.container_apps.observability_secret_configured
    error_message = "The optional observability secret name must be forwarded to the environment module."
  }

  assert {
    condition = (
      module.environment_infrastructure.resolved_contract.api.identity_ids == toset([
        "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-retail-api-dev",
      ]) &&
      module.environment_infrastructure.resolved_contract.migration_job.identity_ids == toset([
        "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-retail-migrator-dev",
      ])
    )
    error_message = "API and migration workloads must retain their distinct existing identity resource IDs."
  }

  assert {
    condition = (
      module.environment_infrastructure.resolved_contract.api.identity_ids != null &&
      length(regexall("(?m)^\\s*app_identity\\s*=\\s*module\\.workload_identities\\.identities\\.app\\s*$", file("${path.root}/main.tf"))) == 1 &&
      length(regexall("(?m)^\\s*migrator_identity\\s*=\\s*module\\.workload_identities\\.identities\\.migrator\\s*$", file("${path.root}/main.tf"))) == 1 &&
      length(regexall("(?m)^\\s*key_vault\\s*=\\s*module\\.key_vault\\s*$", file("${path.root}/main.tf"))) == 1
    )
    error_message = "Identity objects and the Key Vault contract must be passed directly from their existing modules."
  }

  assert {
    condition = {
      for setting in module.environment_infrastructure.resolved_contract.api.env :
      setting.name => setting.value
      if contains(["AZURE_CLIENT_ID", "Database__Username"], setting.name)
      } == {
      AZURE_CLIENT_ID    = "00000000-0000-0000-0000-000000000005"
      Database__Username = "retail_app"
    }
    error_message = "The API must receive the application identity client ID and database username."
  }

  assert {
    condition = {
      for setting in module.environment_infrastructure.resolved_contract.migration_job.env :
      setting.name => setting.value
      if contains(["AZURE_CLIENT_ID", "Database__Username"], setting.name)
      } == {
      AZURE_CLIENT_ID    = "00000000-0000-0000-0000-000000000007"
      Database__Username = "retail_migrator"
    }
    error_message = "The migration job must receive the migrator identity client ID and database username."
  }

  assert {
    condition = {
      for setting in module.environment_infrastructure.resolved_contract.api.env :
      setting.name => setting.value
      if startswith(setting.name, "Database__") && setting.name != "Database__Username"
      } == {
      Database__Database     = "sankrav_retail"
      Database__Host         = "psql-sankrav-common-dev.postgres.database.azure.com"
      Database__MaxPoolSize  = "6"
      Database__Port         = "5432"
      Database__UseEntraAuth = "true"
    }
    error_message = "The API must receive the complete dev database connection contract."
  }

  assert {
    condition = {
      for setting in module.environment_infrastructure.resolved_contract.migration_job.env :
      setting.name => setting.value
      if startswith(setting.name, "Database__") && setting.name != "Database__Username"
      } == {
      Database__Database     = "sankrav_retail"
      Database__Host         = "psql-sankrav-common-dev.postgres.database.azure.com"
      Database__MaxPoolSize  = "6"
      Database__Port         = "5432"
      Database__UseEntraAuth = "true"
    }
    error_message = "The migration job must receive the complete dev database connection contract."
  }

  assert {
    condition = (
      {
        for setting in module.environment_infrastructure.resolved_contract.api.env :
        setting.name => setting.value
        if startswith(setting.name, "Jwt__")
        } == {
        Jwt__KeyVaultKeyId                  = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/jwt-signing-key"
        Jwt__ValidationPublicKeys__version1 = "merchant-public-pem"
      }
    )
    error_message = "The API must receive the existing dev Key Vault signing key."
  }

  assert {
    condition = (
      {
        for setting in module.environment_infrastructure.resolved_contract.api.env :
        setting.name => setting.secret_name
        if setting.secret_name != null && !startswith(setting.name, "HsnService__")
        } == {
        Observability__NewRelic__ApiKey = "new-relic-api-key"
      } &&
      {
        for secret in module.environment_infrastructure.resolved_contract.api.secret_references :
        secret.name => {
          identity            = secret.identity
          key_vault_secret_id = secret.key_vault_secret_id
        } if !startswith(secret.name, "hsn-") && !startswith(secret.name, "account-")
        } == {
        new-relic-api-key = {
          identity            = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/Sankrav-dev-Retail/providers/Microsoft.ManagedIdentity/userAssignedIdentities/id-retail-api-dev"
          key_vault_secret_id = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/new-relic-api-key"
        }
      }
    )
    error_message = "The optional New Relic secret must use the app identity and dev Key Vault URI."
  }

  assert {
    condition = (
      toset(keys(module.environment_infrastructure.resolved_contract.deploy_role_assignments)) == toset(["api", "migrate", "web"]) &&
      alltrue([
        for assignment in values(module.environment_infrastructure.resolved_contract.deploy_role_assignments) :
        assignment.principal_id == "00000000-0000-0000-0000-000000000003" &&
        assignment.role_definition_id == "/subscriptions/00000000-0000-0000-0000-000000000001/providers/Microsoft.Authorization/roleDefinitions/00000000-0000-0000-0000-000000000004"
      ])
    )
    error_message = "All three dev workload RBAC assignments must use the discovered deploy principal and custom role."
  }
}

run "new_relic_dev_settings_are_applied_by_default" {
  command = plan
  variables {
    subscription_id = "00000000-0000-0000-0000-000000000001"
  }

  assert {
    condition = contains([
      for setting in module.environment_infrastructure.resolved_contract.api.env : setting.secret_name
      if setting.name == "Observability__NewRelic__ApiKey"
    ], "new-relic-api-key")
    error_message = "Dev must attach the New Relic Key Vault secret by default."
  }

  assert {
    condition = {
      for setting in module.environment_infrastructure.resolved_contract.api.env :
      setting.name => setting.value
      if contains(["Observability__NewRelic__ServiceName", "Observability__Logging__MinimumLevel"], setting.name)
      } == {
      Observability__NewRelic__ServiceName = "Sankrav.Retail.Api.Dev"
      Observability__Logging__MinimumLevel = "Information"
    }
    error_message = "Dev must use the New Relic dashboard service name and emit successful request logs."
  }
}

run "mail_delivery_can_be_disabled" {
  command = plan
  variables {
    subscription_id               = "00000000-0000-0000-0000-000000000001"
    new_relic_api_key_secret_name = null
    enable_hsn_finder_secrets     = false
  }
  assert {
    condition = {
      for setting in module.environment_infrastructure.resolved_contract.api.env : setting.name => setting.value
      if startswith(setting.name, "Email__")
      } == {
      Email__Enabled      = "false"
      Email__LocalCapture = "false"
    } && length(module.environment_infrastructure.resolved_contract.api.secret_references) == 2
    error_message = "Disabling mail must omit SMTP references from Retail."
  }
}

run "mail_delivery_references_reach_retail" {
  command = plan
  variables {
    subscription_id               = "00000000-0000-0000-0000-000000000001"
    new_relic_api_key_secret_name = null
    enable_mail_delivery          = true
  }
  assert {
    condition = {
      for setting in module.environment_infrastructure.resolved_contract.api.env : setting.name => coalesce(setting.value, setting.secret_name)
      if startswith(setting.name, "Email__") || setting.name == "Identity__OutboxKey"
      } == {
      Email__Enabled      = "true"
      Email__LocalCapture = "false"
      Email__Host         = "dotplus-smtp-host"
      Email__Port         = "587"
      Email__UseStartTls  = "true"
      Email__Username     = "dotplus-smtp-user"
      Email__FromEmail    = "dotplus-smtp-from"
      Email__FromName     = "Sankrav Retail Dev"
      Email__Password     = "dotplus-smtp-pass"
      Identity__OutboxKey = "identity-outbox-key"
    }
    error_message = "Merchant must keep its live mail settings and outbox reference."
  }
  assert {
    condition = {
      for secret in module.environment_infrastructure.resolved_contract.api.secret_references :
      secret.name => secret.key_vault_secret_id if !startswith(secret.name, "hsn-") && !startswith(secret.name, "account-")
      } == {
      dotplus-smtp-host   = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/dotplus-smtp-host"
      dotplus-smtp-user   = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/dotplus-smtp-username"
      dotplus-smtp-pass   = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/dotplus-smtp-password"
      dotplus-smtp-from   = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/dotplus-smtp-from-email"
      identity-outbox-key = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/identity-mail-aes-key"
      } && alltrue([
        for secret in module.environment_infrastructure.resolved_contract.api.secret_references :
        secret.identity == module.workload_identities.identities.app.id
    ])
    error_message = "Merchant must resolve the existing vault references using its own identity."
  }
}

run "hsn_finder_is_a_small_internal_app_with_its_own_secrets" {
  command = plan

  variables {
    subscription_id = "00000000-0000-0000-0000-000000000001"
  }

  assert {
    condition = (
      azurerm_container_app.hsn_finder.name == "ca-retail-hsn-dev" &&
      !azurerm_container_app.hsn_finder.ingress[0].external_enabled &&
      azurerm_container_app.hsn_finder.ingress[0].target_port == 8080 &&
      azurerm_container_app.hsn_finder.template[0].min_replicas == 1 &&
      azurerm_container_app.hsn_finder.template[0].max_replicas == 1 &&
      azurerm_container_app.hsn_finder.template[0].container[0].name == "hsn-finder" &&
      azurerm_container_app.hsn_finder.template[0].container[0].cpu == 0.25 &&
      azurerm_container_app.hsn_finder.template[0].container[0].memory == "0.5Gi" &&
      azurerm_container_app.hsn_finder.template[0].container[0].image == var.initial_images.hsn-finder &&
      azurerm_container_app.hsn_finder.identity[0].identity_ids == toset([azurerm_user_assigned_identity.hsn_finder.id]) &&
      one([
        for setting in azurerm_container_app.hsn_finder.template[0].container[0].env :
        setting.value if setting.name == "GstLookup__Provider"
      ]) == "IndiaCos"
    )
    error_message = "The HSN finder must be one always-on internal 0.25 vCPU / 0.5 GiB replica on its own identity and default to IndiaCos."
  }

  assert {
    condition = (
      {
        for setting in azurerm_container_app.hsn_finder.template[0].container[0].env :
        setting.name => setting.secret_name if setting.secret_name != null
        } == {
        Ai__Endpoint                = "hsn-ai-endpoint"
        Ai__ApiKey                  = "hsn-ai-api-key"
        Ai__Model                   = "hsn-ai-model"
        ApiKey__Key                 = "hsn-service-api-key"
        GstLookup__IndiaCos__ApiKey = "gst-indiacos-key"
        GstLookup__GstinApi__ApiKey = "gst-gstinapi-key"
      } &&
      {
        for secret in azurerm_container_app.hsn_finder.secret : secret.name => secret.key_vault_secret_id
        } == {
        hsn-ai-endpoint     = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/hsn-ai-endpoint"
        hsn-ai-api-key      = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/hsn-ai-api-key"
        hsn-ai-model        = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/hsn-ai-model"
        gst-indiacos-key    = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/hsn-gst-indiacos-api-key"
        gst-gstinapi-key    = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/hsn-gst-gstinapi-api-key"
        hsn-service-api-key = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/hsn-service-api-key"
      } &&
      length([
        for setting in azurerm_container_app.hsn_finder.template[0].container[0].env : setting
        if startswith(setting.name, "Ai__") && setting.value != null
      ]) == 0 &&
      alltrue([
        for secret in azurerm_container_app.hsn_finder.secret :
        secret.identity == azurerm_user_assigned_identity.hsn_finder.id && secret.value == null && length(secret.name) <= 20
      ])
    )
    error_message = "The HSN finder must read its endpoint, model and keys from the Dev vault with its own identity."
  }

  assert {
    condition = (
      toset([for assignment in azurerm_role_assignment.hsn_finder_secret : assignment.scope]) == toset([
        "${module.key_vault.id}/secrets/hsn-ai-endpoint",
        "${module.key_vault.id}/secrets/hsn-ai-api-key",
        "${module.key_vault.id}/secrets/hsn-ai-model",
        "${module.key_vault.id}/secrets/hsn-gst-indiacos-api-key",
        "${module.key_vault.id}/secrets/hsn-gst-gstinapi-api-key",
        "${module.key_vault.id}/secrets/hsn-service-api-key",
      ]) &&
      alltrue([
        for assignment in azurerm_role_assignment.hsn_finder_secret :
        assignment.principal_id == azurerm_user_assigned_identity.hsn_finder.principal_id &&
        assignment.role_definition_name == "Key Vault Secrets User"
      ]) &&
      azurerm_role_assignment.hsn_finder_deploy.scope == azurerm_container_app.hsn_finder.id &&
      azurerm_role_assignment.hsn_finder_deploy.principal_id == data.azurerm_user_assigned_identity.deploy.principal_id
    )
    error_message = "The HSN identity may read only its named secrets, and the deploy identity may release only this app."
  }

  assert {
    condition = (
      {
        for setting in module.environment_infrastructure.resolved_contract.api.env :
        setting.name => setting.secret_name if startswith(setting.name, "HsnService__") && setting.value == null
        } == {
        HsnService__ApiKey = "hsn-service-api-key"
      } &&
      {
        for setting in module.environment_infrastructure.resolved_contract.api.env :
        setting.name => setting.value if startswith(setting.name, "HsnService__") && setting.secret_name == null
        } == {
        HsnService__BaseUrl = "https://ca-retail-hsn-dev.internal.cae-retail-dev.centralindia.azurecontainerapps.io"
      } &&
      {
        for secret in module.environment_infrastructure.resolved_contract.api.secret_references :
        secret.name => secret.key_vault_secret_id if startswith(secret.name, "hsn-")
        } == {
        hsn-service-api-key = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/hsn-service-api-key"
      } &&
      alltrue([
        for secret in module.environment_infrastructure.resolved_contract.api.secret_references :
        secret.identity == module.workload_identities.identities.app.id if startswith(secret.name, "hsn-")
      ]) &&
      output.hsn_finder.origin == "https://ca-retail-hsn-dev.internal.cae-retail-dev.centralindia.azurecontainerapps.io"
    )
    error_message = "The Merchant API must wire the HSN internal URL directly and read only the shared key from the Dev vault."
  }
}

run "hsn_finder_direct_endpoint_and_model_drop_non_secret_vault_refs" {
  command = plan

  variables {
    subscription_id     = "00000000-0000-0000-0000-000000000001"
    hsn_ai_endpoint     = "https://api.openai.com/v1"
    hsn_ai_model        = "gpt-5-mini"
    gst_lookup_provider = "GstinApi"
  }

  assert {
    condition = (
      {
        for setting in azurerm_container_app.hsn_finder.template[0].container[0].env :
        setting.name => setting.value if startswith(setting.name, "Ai__") && setting.secret_name == null
        } == {
        Ai__Endpoint = "https://api.openai.com/v1"
        Ai__Model    = "gpt-5-mini"
      } &&
      one([
        for setting in azurerm_container_app.hsn_finder.template[0].container[0].env :
        setting.value if setting.name == "GstLookup__Provider"
      ]) == "GstinApi" &&
      {
        for secret in azurerm_container_app.hsn_finder.secret : secret.name => secret.key_vault_secret_id
        } == {
        hsn-ai-api-key      = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/hsn-ai-api-key"
        gst-indiacos-key    = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/hsn-gst-indiacos-api-key"
        gst-gstinapi-key    = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/hsn-gst-gstinapi-api-key"
        hsn-service-api-key = "https://kv-sankrav-retail-dev.vault.azure.net/secrets/hsn-service-api-key"
      } &&
      toset([for assignment in azurerm_role_assignment.hsn_finder_secret : assignment.scope]) == toset([
        "${module.key_vault.id}/secrets/hsn-ai-api-key",
        "${module.key_vault.id}/secrets/hsn-gst-indiacos-api-key",
        "${module.key_vault.id}/secrets/hsn-gst-gstinapi-api-key",
        "${module.key_vault.id}/secrets/hsn-service-api-key",
      ])
    )
    error_message = "The Finder must select GstinApi and keep its API keys backed by Key Vault with direct AI settings."
  }
}

run "hsn_finder_can_skip_secrets" {
  command = plan

  variables {
    subscription_id           = "00000000-0000-0000-0000-000000000001"
    enable_hsn_finder_secrets = false
  }

  assert {
    condition = (
      length(azurerm_container_app.hsn_finder.secret) == 0 &&
      length(azurerm_role_assignment.hsn_finder_secret) == 0 &&
      length([
        for setting in module.environment_infrastructure.resolved_contract.api.env : setting
        if startswith(setting.name, "HsnService__")
      ]) == 0 &&
      length([
        for secret in module.environment_infrastructure.resolved_contract.api.secret_references : secret
        if startswith(secret.name, "hsn-")
      ]) == 0
    )
    error_message = "Placeholder provisioning must not reference HSN secrets that do not exist yet."
  }
}

run "tenant_files_storage_is_private_lifecycle_managed_and_scoped_to_merchant_api" {
  command = plan

  variables {
    subscription_id = "00000000-0000-0000-0000-000000000001"
  }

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
    condition = (
      {
        for setting in module.environment_infrastructure.resolved_contract.api.env :
        setting.name => setting.value
        if startswith(setting.name, "FileStorage__") && setting.secret_name == null
        } == {
        FileStorage__Provider                = "AzureBlob"
        FileStorage__BlobServiceUri          = "https://stsankravretailfiles.blob.core.windows.net"
        FileStorage__ContainerName           = "tenant-files"
        FileStorage__ManagedIdentityClientId = module.workload_identities.identities.app.client_id
      } &&
      output.tenant_files_storage == {
        account_name   = "stsankravretailfiles"
        account_id     = azapi_resource.tenant_files_storage.id
        service_uri    = "https://stsankravretailfiles.blob.core.windows.net"
        container_name = "tenant-files"
      } &&
      alltrue([
        for setting in concat(
          azurerm_container_app.hsn_finder.template[0].container[0].env,
        ) : !startswith(setting.name, "FileStorage__")
      ])
    )
    error_message = "Dev must wire FileStorage__* exclusively to the Merchant API and publish the tenant_files_storage output."
  }
}

run "rejects_invalid_tenant_files_storage_account_name" {
  command = plan

  variables {
    subscription_id                   = "00000000-0000-0000-0000-000000000001"
    tenant_files_storage_account_name = "Sankrav.Retail-Files"
  }

  expect_failures = [var.tenant_files_storage_account_name]
}

run "audit_storage_is_private_worm_unlocked_and_least_privilege" {
  command = plan

  variables {
    subscription_id = "00000000-0000-0000-0000-000000000001"
  }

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
      !can(regex("role_definition_name\\s*=\\s*\"[^\"]*(Contributor|Storage (Blob|Table) Data|Owner)[^\"]*\"", file("${path.root}/audit-storage.tf"))) &&
      !can(regex("container_app_deployer|data\\.azurerm_user_assigned_identity\\.deploy", file("${path.root}/audit-storage.tf")))
    )
    error_message = "Audit account must use only the two bootstrap custom roles (no built-in Contributor/Storage Data roles) and grant deploy nothing on the rotator job."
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
    condition = (
      azurerm_container_app_job.audit_table_rotator.name == "caj-retail-audit-dev" &&
      azurerm_container_app_job.audit_table_rotator.container_app_environment_id == module.environment_infrastructure.environment_id &&
      azurerm_container_app_job.audit_table_rotator.identity[0].type == "UserAssigned" &&
      azurerm_container_app_job.audit_table_rotator.identity[0].identity_ids == toset([azurerm_user_assigned_identity.audit_rotator.id]) &&
      length(azurerm_container_app_job.audit_table_rotator.schedule_trigger_config) == 1 &&
      azurerm_container_app_job.audit_table_rotator.schedule_trigger_config[0].cron_expression == "15 0,12 * * *" &&
      can(regex("^mcr\\.microsoft\\.com/azure-cli@sha256:[0-9a-f]{64}$", azurerm_container_app_job.audit_table_rotator.template[0].container[0].image)) &&
      {
        for setting in azurerm_container_app_job.audit_table_rotator.template[0].container[0].env :
        setting.name => setting.value
        } == {
        AZURE_CLIENT_ID            = azurerm_user_assigned_identity.audit_rotator.client_id
        AUDIT_ACCOUNT              = "stsankravretailaudit"
        AUDIT_TABLE_PREFIX         = "audit"
        AUDIT_TABLE_RETENTION_DAYS = "8"
        AUDIT_TABLE_LEAD_DAYS      = "3"
      } &&
      strcontains(azurerm_container_app_job.audit_table_rotator.template[0].container[0].args[0], "az login --identity --client-id \"$AZURE_CLIENT_ID\" --allow-no-subscriptions") &&
      strcontains(azurerm_container_app_job.audit_table_rotator.template[0].container[0].args[0], "if [ -n \"$${AZURE_FEDERATED_TOKEN_FILE:-}\" ]; then") &&
      strcontains(azurerm_container_app_job.audit_table_rotator.template[0].container[0].args[0], "az login --service-principal --username \"$${AZURE_CLIENT_ID:?}\" --tenant \"$${AZURE_TENANT_ID:?}\"") &&
      strcontains(azurerm_container_app_job.audit_table_rotator.template[0].container[0].args[0], "--federated-token \"@$AZURE_FEDERATED_TOKEN_FILE\" --allow-no-subscriptions") &&
      strcontains(azurerm_container_app_job.audit_table_rotator.template[0].container[0].args[0], "--auth-mode")
    )
    error_message = "Audit table rotator job must run on schedule with a digest-pinned azure-cli image, user-assigned identity sign-in, and login auth mode."
  }

  assert {
    condition = (
      {
        for setting in module.environment_infrastructure.resolved_contract.api.env :
        setting.name => setting.value
        if startswith(setting.name, "Audit__") && setting.secret_name == null
        } == {
        Audit__Provider                = "Azure"
        Audit__BlobServiceUri          = "https://stsankravretailaudit.blob.core.windows.net"
        Audit__TableServiceUri         = "https://stsankravretailaudit.table.core.windows.net"
        Audit__ContainerName           = "audit"
        Audit__TableNamePrefix         = "audit"
        Audit__ShipIntervalMinutes     = "15"
        Audit__ManagedIdentityClientId = module.workload_identities.identities.app.client_id
      } &&
      output.audit_storage == {
        account_name      = "stsankravretailaudit"
        account_id        = azapi_resource.audit_storage.id
        blob_service_uri  = "https://stsankravretailaudit.blob.core.windows.net"
        table_service_uri = "https://stsankravretailaudit.table.core.windows.net"
        container_name    = "audit"
        table_name_prefix = "audit"
        retention_days    = 1
        rotator_job_name  = "caj-retail-audit-dev"
        rotator_identity  = "id-retail-audit-dev"
      } &&
      alltrue([
        for setting in concat(
          azurerm_container_app.hsn_finder.template[0].container[0].env,
        ) : !startswith(setting.name, "Audit__")
      ])
    )
    error_message = "Dev must wire Audit__* exclusively to the Merchant API and publish the audit_storage output."
  }
}

run "rejects_invalid_audit_storage_account_name" {
  command = plan

  variables {
    subscription_id            = "00000000-0000-0000-0000-000000000001"
    audit_storage_account_name = "Sankrav.Retail-Audit"
  }

  expect_failures = [var.audit_storage_account_name]
}

run "rejects_invalid_audit_storage_replication" {
  command = plan

  variables {
    subscription_id           = "00000000-0000-0000-0000-000000000001"
    audit_storage_replication = "Premium_LRS"
  }

  expect_failures = [var.audit_storage_replication]
}

run "rejects_audit_retention_days_below_minimum" {
  command = plan

  variables {
    subscription_id      = "00000000-0000-0000-0000-000000000001"
    audit_retention_days = 0
  }

  expect_failures = [var.audit_retention_days]
}

run "rejects_audit_retention_days_above_maximum" {
  command = plan

  variables {
    subscription_id      = "00000000-0000-0000-0000-000000000001"
    audit_retention_days = 3651
  }

  expect_failures = [var.audit_retention_days]
}

run "merchant_domain_is_opt_in" {
  command = plan
  variables {
    subscription_id = "00000000-0000-0000-0000-000000000001"
  }
  assert {
    condition     = length(azurerm_container_app_custom_domain.merchant) == 0
    error_message = "Default plans must leave DNS and existing bindings alone."
  }
}

run "retail_links_use_the_imported_merchant_domain" {
  command = plan
  variables {
    subscription_id   = "00000000-0000-0000-0000-000000000001"
    merchant_hostname = "retail.sankrav.com"
  }
  assert {
    condition = (
      azurerm_container_app_custom_domain.merchant["retail"].name == var.merchant_hostname &&
      azurerm_container_app_custom_domain.merchant["retail-receiver"].name == "retail-receiver.sankrav.com" &&
      { for env in module.environment_infrastructure.resolved_contract.api.env : env.name => env.value }["App__BaseUrl"] == "https://retail.sankrav.com"
    )
    error_message = "Both Retail host bindings and the browser origin must agree."
  }
}

run "rejects_a_url_instead_of_a_host" {
  command = plan
  variables {
    subscription_id   = "00000000-0000-0000-0000-000000000001"
    merchant_hostname = "https://retail.sankrav.com/path"
  }
  expect_failures = [var.merchant_hostname]
}

run "publisher_and_receiver" {
  command = plan
  variables {
    subscription_id = "00000000-0000-0000-0000-000000000001"
    mobile_links = {
      android_package     = "com.sankrav.retail.staging"
      android_cert_sha256 = "${join(":", [for i in range(32) : "AB"])}"
      apple_app_id        = "AB12345678.com.sankrav.retail.staging"
    }
  }
  assert {
    condition = (
      can(regex("^[a-f0-9]{64}$", terraform_data.api_revision.input)) &&
      module.environment_infrastructure.resolved_contract.web.PUBLIC_ORIGIN == "https://retail.sankrav.com" &&
      module.environment_infrastructure.resolved_contract.web.RECEIVER_ORIGIN == "https://retail-receiver.sankrav.com" &&
      module.environment_infrastructure.resolved_contract.web.RECEIVER_TARGET == "http://ca-retail-api-dev:8081" &&
      module.environment_infrastructure.resolved_contract.web.ANDROID_PACKAGE == var.mobile_links.android_package &&
      module.environment_infrastructure.resolved_contract.web.APPLE_APP_ID == var.mobile_links.apple_app_id &&
      one(azapi_update_resource.receiver_port.body.properties.configuration.ingress.additionalPortMappings).external == false &&
      one(azapi_update_resource.receiver_port.body.properties.configuration.ingress.additionalPortMappings).targetPort == 8081
    )
    error_message = "The receiver must use a distinct host and a private API listener."
  }
  assert {
    condition = (
      { for item in module.environment_infrastructure.resolved_contract.api.env : item.name => item.value if startswith(item.name, "Account__") } == {
        Account__Issuer                        = "https://identity.sankrav.com"
        Account__Publisher                     = local.account.publisher
        Account__Workload                      = "retail-api-dev"
        Account__ReceiverPort                  = "8081"
        Account__KeyDirectory                  = "/var/retail-keys"
        Account__ClientCertificate             = "/run/retail-identity/account-cert"
        Account__ClientPrivateKey              = "/run/retail-identity/account-key"
        Account__PublicOrigin                  = "https://retail.sankrav.com"
        Account__ReceiverOrigin                = "https://retail-receiver.sankrav.com"
        Account__Channels__android__ReturnLink = "https://retail.sankrav.com/app-return/android"
        Account__Channels__ios__ReturnLink     = "https://retail.sankrav.com/app-return/ios"
      } &&
      length([for secret in module.environment_infrastructure.resolved_contract.api.secret_references : secret
      if startswith(secret.key_vault_secret_id, "${module.key_vault.vault_uri}secrets/retail-publisher-")]) == 2 &&
      azapi_resource.retail_keys_mount.body.properties.azureFile.identity == "system"
    )
    error_message = "Publisher must use the Retail certificate, key share and exact origin bindings."
  }
}

run "reject_foreign_group" {
  command = plan
  variables {
    subscription_id     = "00000000-0000-0000-0000-000000000001"
    resource_group_name = "Sankrav-dev-Common"
  }
  expect_failures = [var.resource_group_name]
}

run "reject_unrestricted_ingress" {
  command = plan
  variables {
    subscription_id = "00000000-0000-0000-0000-000000000001"
    proxy_cidrs     = ["0.0.0.0/0"]
  }
  expect_failures = [var.proxy_cidrs]
}
