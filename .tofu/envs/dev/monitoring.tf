variable "alert_email" {
  description = "Optional operations address for Retail Container App restarts."
  type        = string
  default     = ""
  validation {
    condition     = var.alert_email == "" || can(regex("^[^@ ]+@[^@ ]+[.][^@ ]+$", var.alert_email))
    error_message = "Use an email address for alerts or leave it empty."
  }
}

resource "azurerm_monitor_action_group" "retail" {
  count               = var.alert_email == "" ? 0 : 1
  name                = "ag-sankrav-retail-dev"
  short_name          = "retail-dev"
  resource_group_name = data.azurerm_resource_group.main.name

  email_receiver {
    name          = "operations"
    email_address = var.alert_email
  }
}

resource "azurerm_monitor_metric_alert" "restarts" {
  for_each = var.alert_email == "" ? {} : {
    api = module.environment_infrastructure.api_id
    web = module.environment_infrastructure.web_id
    hsn = azurerm_container_app.hsn_finder.id
  }
  name                = "retail-dev-${each.key}-restarts"
  resource_group_name = data.azurerm_resource_group.main.name
  scopes              = [each.value]
  severity            = 2
  frequency           = "PT5M"
  window_size         = "PT15M"
  criteria {
    metric_namespace = "Microsoft.App/containerApps"
    metric_name      = "RestartCount"
    aggregation      = "Total"
    operator         = "GreaterThan"
    threshold        = 0
  }
  action {
    action_group_id = azurerm_monitor_action_group.retail[0].id
  }
}
