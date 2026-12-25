variable "alert_email" {
  description = "Optional operations address. It creates an action group that emails it."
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
