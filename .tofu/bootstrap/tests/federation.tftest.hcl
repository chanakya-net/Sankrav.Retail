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

run "state_access_requires_main_or_protected_infra" {
  command = plan

  plan_options {
    target = [
      azurerm_federated_identity_credential.plan_main_immutable,
      azurerm_federated_identity_credential.infra_apply_immutable,
    ]
  }

  assert {
    condition     = azurerm_federated_identity_credential.plan_main_immutable.subject == "${var.github_subject_prefix}:ref:refs/heads/main"
    error_message = "Only the main branch may sign in as the Retail state reader."
  }

  assert {
    condition = alltrue([
      for env, credential in azurerm_federated_identity_credential.infra_apply_immutable :
      credential.subject == "${var.github_subject_prefix}:environment:${env}-infra"
    ])
    error_message = "State writers require the matching protected infrastructure environment."
  }
}
