variable "proxy_cidrs" {
  description = "Trusted internal ingress networks. Confirm against the Retail environment before activation."
  type        = list(string)
  default     = ["100.100.0.0/17"]
  validation {
    condition = length(var.proxy_cidrs) > 0 && alltrue([for cidr in var.proxy_cidrs :
      can(cidrnetmask(cidr)) && can(regex("^(100[.]100[.]|10[.]|172[.](1[6-9]|2[0-9]|3[01])[.]|192[.]168[.]).*/(1[7-9]|2[0-9]|3[0-2])$", cidr))
    ])
    error_message = "Provide dedicated private ingress CIDRs of /17 or narrower."
  }
}

variable "mobile_links" {
  description = "Set before distributing signed apps. Fingerprints are colon-separated hex, comma-separated for multiple signers."
  type = object({
    android_package     = string
    android_cert_sha256 = string
    apple_app_id        = string
  })
  default = null
  validation {
    condition = var.mobile_links == null ? true : (
      can(regex("^com[.]sankrav[.]retail([.](dev|staging))?$", var.mobile_links.android_package)) &&
      alltrue([for fp in split(",", var.mobile_links.android_cert_sha256) : can(regex("^([a-fA-F0-9]{2}:){31}[a-fA-F0-9]{2}$", trimspace(fp)))]) &&
      can(regex("^[A-Z0-9]{10}[.]com[.]sankrav[.]retail([.](dev|staging))?$", var.mobile_links.apple_app_id))
    )
    error_message = "Supply signed Retail Android and Apple identities."
  }
}

locals {
  account = {
    issuer          = "https://identity.sankrav.com"
    publisher       = "https://ca-id-publisher-dev.blackdune-a8fc923c.centralindia.azurecontainerapps.io"
    workload        = "retail-api-dev"
    public_origin   = "https://retail.sankrav.com"
    receiver_origin = "https://retail-receiver.sankrav.com"
    proxy_cidrs     = var.proxy_cidrs
    key_mount       = azapi_resource.retail_keys_mount.name
    mobile_links    = var.mobile_links
  }
}

# AzureRM does not model additional TCP ports. Reassert the private mapping after API configuration changes.
resource "azapi_update_resource" "receiver_port" {
  type        = "Microsoft.App/containerApps@2025-07-01"
  resource_id = module.environment_infrastructure.api_id
  body = {
    properties = {
      configuration = {
        ingress = {
          additionalPortMappings = [{ external = false, targetPort = 8081, exposedPort = 8081 }]
        }
      }
    }
  }
  lifecycle {
    replace_triggered_by = [terraform_data.api_revision]
  }
}

resource "terraform_data" "api_revision" {
  input = module.environment_infrastructure.api_configuration_fingerprint
}
