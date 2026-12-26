mock_provider "azurerm" {
  mock_resource "azurerm_user_assigned_identity" {
    defaults = {
      id = "/subscriptions/00000000-0000-0000-0000-000000000001/resourceGroups/test/providers/Microsoft.ManagedIdentity/userAssignedIdentities/test"
    }
  }
}

variables {
  subscription_id            = "00000000-0000-0000-0000-000000000001"
  state_storage_account_name = "retailteststate"
}

run "state_reader_requires_main" {
  command = plan

  plan_options {
    target = [
      azurerm_federated_identity_credential.plan_main_immutable,
    ]
  }

  assert {
    condition     = azurerm_federated_identity_credential.plan_main_immutable.subject == "${var.github_subject_prefix}:ref:refs/heads/main"
    error_message = "Only the main branch may sign in as the Retail state reader."
  }
}
