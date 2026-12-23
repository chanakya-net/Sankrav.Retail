variable "subscription_id" {
  description = "Azure subscription"
  type        = string
}

variable "resource_group_name" {
  description = "The single resource group, created in bootstrap"
  type        = string
  default     = "Sankrav-dev-Retail"
  validation {
    condition     = var.resource_group_name == "Sankrav-dev-Retail"
    error_message = "Only the dedicated Retail Dev group is supported."
  }
}

variable "location" {
  description = "Azure region for Dev workloads other than PostgreSQL"
  type        = string
  default     = "centralindia"
}

variable "secret_officer_object_ids" {
  description = <<-EOT
    Object IDs allowed to write secret values by hand. Key Vault's
    data plane is not implied by Owner on the subscription, so without an entry
    here `az keyvault secret set` is denied. Find yours with
    `az ad signed-in-user show --query id -o tsv`.
  EOT
  type        = list(string)
  default     = []
}

variable "initial_images" {
  description = "First reviewed Retail release. Infrastructure uses live images after first provision."
  type = object({
    api        = string
    web        = string
    migrate    = string
    hsn-finder = string
  })
  validation {
    condition = alltrue([for name, ref in var.initial_images :
      startswith(ref, "ghcr.io/chanakya-net/sankrav.retail/${name}@") && can(regex("@sha256:[a-f0-9]{64}$", ref)) && length(split("@", ref)) == 2
    ])
    error_message = "Use matching digest-pinned images from the Retail Build manifest."
  }
}

variable "new_relic_api_key_secret_name" {
  description = "Out-of-band Key Vault secret name, or null for first-time provisioning before the key exists"
  type        = string
  default     = "new-relic-api-key"
}

variable "enable_mail_delivery" {
  description = "Attach the Dev SMTP references. Disable only for a reviewed offline plan."
  type        = bool
  default     = true
  nullable    = false
}

variable "enable_hsn_finder_secrets" {
  description = "Attach the HSN finder Key Vault references to it and to the Merchant API. Disable only for a reviewed offline plan."
  type        = bool
  default     = true
  nullable    = false
}

variable "hsn_ai_endpoint" {
  description = "Optional plain-text OpenAI-compatible base URL for HSN finder. When set, replaces the hsn-ai-endpoint Key Vault secret reference."
  type        = string
  default     = null
  nullable    = true
}

variable "hsn_ai_model" {
  description = "Optional plain-text AI model name for HSN finder. When set, replaces the hsn-ai-model Key Vault secret reference."
  type        = string
  default     = null
  nullable    = true
}

variable "gst_lookup_provider" {
  description = "GST registration provider selected by the GST Info Finder."
  type        = string
  default     = "IndiaCos"
  nullable    = false

  validation {
    condition     = contains(["IndiaCos", "GstinApi"], var.gst_lookup_provider)
    error_message = "gst_lookup_provider must be IndiaCos or GstinApi."
  }
}

variable "key_vault_name" {
  description = "Globally unique name for the dev Key Vault"
  type        = string
}

variable "tenant_files_storage_account_name" {
  description = "Globally unique name for the dev tenant-files Azure Storage Account (3-24 lowercase letters and digits)"
  type        = string
  default     = "stsankravretailfiles"
  nullable    = false

  validation {
    condition     = can(regex("^[a-z0-9]{3,24}$", var.tenant_files_storage_account_name))
    error_message = "tenant_files_storage_account_name must be 3-24 lowercase letters and numbers."
  }
}

variable "audit_storage_account_name" {
  description = "Globally unique name for the dev Merchant audit trail Azure Storage Account (3-24 lowercase letters and digits)"
  type        = string
  default     = "stsankravretailaudit"
  nullable    = false

  validation {
    condition     = can(regex("^[a-z0-9]{3,24}$", var.audit_storage_account_name))
    error_message = "audit_storage_account_name must be 3-24 lowercase letters and numbers."
  }
}

variable "audit_storage_replication" {
  description = <<-EOT
    Azure Storage SKU name for the audit trail account (Dev uses Standard_LRS;
    production chooses Standard_ZRS or Standard_GRS).
  EOT
  type        = string
  default     = "Standard_LRS"
  nullable    = false

  validation {
    condition     = contains(["Standard_LRS", "Standard_ZRS", "Standard_GRS", "Standard_GZRS"], var.audit_storage_replication)
    error_message = "audit_storage_replication must be Standard_LRS, Standard_ZRS, Standard_GRS, or Standard_GZRS."
  }
}

variable "audit_retention_days" {
  description = <<-EOT
    Container-level WORM retention period in days (Dev keeps 1 day unlocked so
    Dev stays rebuildable; production uses 2920 days).
  EOT
  type        = number
  default     = 1
  nullable    = false

  validation {
    condition = (
      var.audit_retention_days >= 1 &&
      var.audit_retention_days <= 3650 &&
      var.audit_retention_days == floor(var.audit_retention_days)
    )
    error_message = "audit_retention_days must be an integer between 1 and 3650."
  }
}
