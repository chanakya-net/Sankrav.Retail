resource "azurerm_container_app" "api" {
  name                         = "ca-retail-api-${var.env}"
  container_app_environment_id = azurerm_container_app_environment.main.id
  resource_group_name          = var.resource_group_name
  revision_mode                = "Single"
  workload_profile_name        = "Consumption"

  identity {
    type         = "UserAssigned"
    identity_ids = [var.app_identity.id]
  }

  dynamic "secret" {
    for_each = var.new_relic_api_key_secret_name == null ? [] : [var.new_relic_api_key_secret_name]

    content {
      name                = "new-relic-api-key"
      identity            = var.app_identity.id
      key_vault_secret_id = "${var.key_vault.vault_uri}secrets/${secret.value}"
    }
  }

  dynamic "secret" {
    for_each = local.hsn_secret_references

    content {
      name                = secret.key
      identity            = var.app_identity.id
      key_vault_secret_id = "${var.key_vault.vault_uri}secrets/${secret.value}"
    }
  }

  dynamic "secret" {
    for_each = merge(local.mail_secret_references, local.account_secrets)

    content {
      name                = secret.key
      identity            = var.app_identity.id
      key_vault_secret_id = "${var.key_vault.vault_uri}secrets/${secret.value}"
    }
  }

  ingress {
    external_enabled           = false
    allow_insecure_connections = false
    target_port                = 8080
    transport                  = "auto"

    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    min_replicas = 1
    max_replicas = 1

    http_scale_rule {
      name                = "http-concurrency"
      concurrent_requests = "50"
    }

    dynamic "volume" {
      for_each = var.account == null ? [] : [var.account.key_mount]
      content {
        name          = "retail-keys"
        storage_type  = "AzureFile"
        storage_name  = volume.value
        mount_options = "uid=1654,gid=1654,dir_mode=0700,file_mode=0600"
      }
    }
    dynamic "volume" {
      for_each = var.account == null ? [] : [true]
      content {
        name         = "publisher"
        storage_type = "Secret"
      }
    }

    container {
      dynamic "volume_mounts" {
        for_each = var.account == null ? {} : {
          retail-keys = "/var/retail-keys"
          publisher   = "/run/retail-identity"
        }
        content {
          name = volume_mounts.key
          path = volume_mounts.value
        }
      }

      name   = "api"
      image  = coalesce(var.application_images.api, var.bootstrap_image)
      cpu    = local.api_resources[var.env].cpu
      memory = local.api_resources[var.env].memory

      dynamic "env" {
        for_each = local.api_environment

        content {
          name  = env.key
          value = env.value
        }
      }

      dynamic "env" {
        for_each = var.new_relic_api_key_secret_name == null ? [] : [var.new_relic_api_key_secret_name]

        content {
          name        = "Observability__NewRelic__ApiKey"
          secret_name = "new-relic-api-key"
        }
      }

      dynamic "env" {
        for_each = local.hsn_secret_environment

        content {
          name        = env.key
          secret_name = env.value
        }
      }

      dynamic "env" {
        for_each = local.mail_secret_environment

        content {
          name        = env.key
          secret_name = env.value
        }
      }

      startup_probe {
        transport               = "HTTP"
        path                    = "/health/live"
        port                    = 8080
        failure_count_threshold = 30
        interval_seconds        = 10
        timeout                 = 5
      }

      liveness_probe {
        transport               = "HTTP"
        path                    = "/health/live"
        port                    = 8080
        failure_count_threshold = 3
        interval_seconds        = 10
        timeout                 = 5
      }

      readiness_probe {
        transport               = "HTTP"
        path                    = "/health/ready"
        port                    = 8080
        failure_count_threshold = 3
        interval_seconds        = 10
        timeout                 = 5
      }
    }
  }

}
