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

variable "enable_hsn_finder_secrets" {
  description = "Let the HSN finder identity read its own Key Vault secrets. Disabling this removes that access."
  type        = bool
  default     = true
  nullable    = false
}

variable "hsn_ai_endpoint" {
  description = "Keep the value that was applied before. When set, the HSN finder identity has no access to the hsn-ai-endpoint secret."
  type        = string
  default     = null
  nullable    = true
}

variable "hsn_ai_model" {
  description = "Keep the value that was applied before. When set, the HSN finder identity has no access to the hsn-ai-model secret."
  type        = string
  default     = null
  nullable    = true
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
