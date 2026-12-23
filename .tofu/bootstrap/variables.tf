variable "subscription_id" {
  description = "Azure subscription that hosts Sankrav Retail dev"
  type        = string
}

variable "location" {
  description = "Azure region for the dev resource group"
  type        = string
  default     = "centralindia"
}

variable "resource_group_name" {
  description = "Resource group that hosts Sankrav Retail dev"
  type        = string
  default     = "Sankrav-dev-Retail"
  validation {
    condition     = var.resource_group_name == "Sankrav-dev-Retail"
    error_message = "Only the dedicated Retail Dev group is supported."
  }
}


variable "github_subject_prefix" {
  description = "Immutable GitHub Actions OIDC subject prefix returned by the repository OIDC settings API"
  type        = string
  default     = "repo:chanakya-net@43135504/Sankrav.Retail@1192608839"

  validation {
    condition     = can(regex("^repo:[A-Za-z0-9-]+@[0-9]+/[A-Za-z0-9._-]+@[0-9]+$", var.github_subject_prefix))
    error_message = "Expected repo:OWNER@OWNER_ID/REPOSITORY@REPOSITORY_ID."
  }
}

variable "state_storage_account_name" {
  description = "Globally unique storage account for OpenTofu state (3-24 chars, lowercase alphanumeric)"
  type        = string

  validation {
    condition     = can(regex("^[a-z0-9]{3,24}$", var.state_storage_account_name))
    error_message = "Must be 3-24 lowercase alphanumeric characters."
  }
}
