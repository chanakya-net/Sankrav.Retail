variable "merchant_hostname" {
  description = "Enable both managed certificates after DNS verification. Leave empty during bootstrap."
  type        = string
  default     = ""
  nullable    = false

  validation {
    condition     = contains(["", "retail.sankrav.com"], var.merchant_hostname)
    error_message = "Enable hosted DNS only after both Retail CNAME and TXT records resolve."
  }
}

# DotPlus owns DNS. Bind issued certificates once and import the bindings before handing over to CI.
locals {
  hosts = var.merchant_hostname == "" ? {} : {
    retail          = var.merchant_hostname
    retail-receiver = "retail-receiver.sankrav.com"
  }
}

resource "azapi_resource" "certificate" {
  for_each  = local.hosts
  type      = "Microsoft.App/managedEnvironments/managedCertificates@2025-07-01"
  parent_id = module.environment_infrastructure.environment_id
  location  = var.location
  name      = "cert-${each.key}-dev"
  body = {
    properties = {
      subjectName             = each.value
      domainControlValidation = "CNAME"
    }
  }
  lifecycle {
    prevent_destroy = true
  }
}

resource "azurerm_container_app_custom_domain" "merchant" {
  for_each         = local.hosts
  name             = each.value
  container_app_id = module.environment_infrastructure.web_id
  # AzureRM validates uploaded certificate IDs, whereas Azure issues managedCertificates.
  # Import the binding after issuance. The release checks verify live SNI for each hostname.
  lifecycle {
    prevent_destroy = true
    ignore_changes  = [certificate_binding_type, container_app_environment_certificate_id]
  }
}

output "dns" {
  sensitive = true
  value = {
    target       = module.environment_infrastructure.web_fqdn
    verification = module.environment_infrastructure.validation_id
    hosts        = [local.account.public_origin, local.account.receiver_origin]
  }
}
