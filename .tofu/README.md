# Dev Infrastructure

OpenTofu for `dev`, the only Azure environment (synthetic test data in one resource group). Use the OpenTofu version pinned in [`.opentofu-version`](.opentofu-version). Design, identities and invariants: [architecture_doc/architecture.md](architecture_doc/architecture.md).

Real `tfvars`, state and saved plans never go in Git.

Dev references the `new-relic-api-key` Key Vault secret by default for Merchant API telemetry (`Sankrav.Retail.Api.Dev`, minimum level `Information`). Populate the secret out of band before deploying; set `new_relic_api_key_secret_name = null` only for initial placeholder provisioning.

## Local checks

Run from the repository root:

```bash
tofu -chdir=.tofu/envs/dev init -backend=false
tofu -chdir=.tofu/envs/dev test
bash .github/scripts/test-delivery-contracts.sh
bash .tofu/scripts/tests/check-container-app-egress.test.sh
bash .tofu/scripts/tests/guard-dev-egress-plan.test.sh
```

To initialize against remote state:

```bash
tofu -chdir=.tofu/envs/dev init \
  -backend-config="subscription_id=$AZURE_SUBSCRIPTION_ID" \
  -backend-config="resource_group_name=$AZURE_RESOURCE_GROUP" \
  -backend-config="storage_account_name=$AZURE_STATE_STORAGE_ACCOUNT_NAME"
```

## Workflows and GitHub configuration

> **Deployment is paused.** The flow is being rebuilt after the rename to Sankrav Retail. `deploy-dev.yml` stops at its first step, and `build.yml` publishes no images. The steps below describe the flow before the pause.

See `.github/workflows/infra-plan.yml`, `deploy-dev.yml`, `build.yml`, and `oidc-smoke-test.yml` for triggers and repository/environment variable bindings.

- Both `dev-infra` (`AZURE_CLIENT_ID_INFRA`) and `dev` (`AZURE_CLIENT_ID_DEPLOY`) GitHub environments require reviewers; federated identities trust only those environments, pull requests, and `main`.
- All Dev deployment actions no-op until `RELEASE_DEPLOYMENTS_ENABLED` is `true`.

## Publish and deploy the applications

### One run for a complete release

1. Wait for the **Build** on the merged `main` commit to finish publishing both application stacks. If the commit only built one stack, run **Build** manually on `main` for a complete manifest.
2. Run **Infra and App Deployment** on `main` once. Select `deploy-dev-all` and leave the app checkboxes unticked. This mode uses all apps, requires the [verified merchant hostname](#sankrav-retail-merchant-hostname-cutover) and accepts only a single complete Build for the dispatch commit. The workflow verifies anonymous pulls and the Dev approval gate before it can start infrastructure work.
3. Review the plan and approve **dev-infra** if infrastructure changes are proposed. The existing plan digest, live settings, image, ingress and TLS checks still apply. If the plan fails or approval is rejected, the application step cannot start.
4. Approve **dev** in that same run after checking the image digests. The workflow runs migrations and runtime grants, rolls out the verified images, then checks both web apps and the merchant hostname. A failed application release attempts image rollback. Infrastructure changes and database migrations remain in place.

### Separate releases

Use `apply-dev-infrastructure` for infrastructure alone. For a selective application release, choose `deploy-dev-apps` and tick the apps to deploy. This mode can use an earlier verified Build for an unchanged stack. Unticked apps keep their images. Both application modes require public packages and `GHCR_PUBLIC=true`.

Public smoke checks do not sign in; exercise sign-in, mail, and signed API-to-API calls manually when touched.

## First deployment

For a new subscription or resource group. Keep `RELEASE_DEPLOYMENTS_ENABLED` off until step 8 passes.

1. **Subscription.** Select the subscription explicitly, register required resource providers (both roots disable automatic registration), and verify Central India Container Apps quota.
2. **Bootstrap.** Copy `bootstrap/` without `backend.tf` to a private directory, populate `terraform.tfvars` from `terraform.tfvars.example` (import `azurerm_resource_group.shared` if pre-existing), and apply a reviewed plan. Restore `backend.tf` and run `tofu init -migrate-state` (`bootstrap.tfstate` in `tfstate`). Requires subscription `Owner` (or `Contributor` + `User Access Administrator`) plus `Storage Blob Data Contributor`.
3. **GitHub.** Configure the `dev-infra` and `dev` environments, reviewers, and workflow variables.
4. **Database first.** Initialize `envs/dev` with `enable_mail_delivery = false` and `enable_hsn_finder_secrets = false`. Apply `-target=module.database` with an empty firewall allowlist first, then apply the full root (apps start on placeholder images).
5. **Firewall.** Discover Container Apps outbound IPs and guard the plan before applying:

   ```bash
   advertised="$(.tofu/scripts/check-container-app-egress.sh --list-advertised \
     --environment dev --resource-group "$AZURE_RESOURCE_GROUP")"
   export TF_VAR_container_apps_outbound_ips
   TF_VAR_container_apps_outbound_ips="$(jq -c '.dev' <<<"$advertised")"
   tofu -chdir=.tofu/envs/dev plan -out=dev.tfplan
   .tofu/scripts/guard-dev-egress-plan.sh --plan-file .tofu/envs/dev/dev.tfplan \
     --resource-group "$AZURE_RESOURCE_GROUP" --postgres-server "$TOFU_DEV_POSTGRES_SERVER_NAME"
   ```

6. **Secrets.** Populate Key Vault secrets out of band, grant the Licensing API identity secret-scoped read access on the four shared SMTP secrets (OpenTofu grants `Key Vault Secrets User` on the Dev vault only to the Merchant API), then remove both `tfvars` overrides and re-apply:
   - Dev vault: `dotplus-smtp-host`, `dotplus-smtp-username`, `dotplus-smtp-password`, `dotplus-smtp-from-email` (feeding Merchant `Email__*` and Licensing `AdminMail__*`), `identity-mail-aes-key` (base64 32-byte `Identity__OutboxKey`), `hsn-service-api-key`, `hsn-ai-api-key` (plus `hsn-ai-endpoint` and `hsn-ai-model` unless set via `TOFU_DEV_HSN_AI_*` variables), `hsn-gst-indiacos-api-key`, and `hsn-gst-gstinapi-api-key`.
   - Sankrav Retail Admin vault: two independent base64 32-byte keys (`console-mfa-v1`, `console-session-signing`), plus Razorpay Test Mode keys (`razorpay-test-key-id`, `razorpay-test-key-secret`).

   ```bash
   vault_id="$(tofu -chdir=.tofu/envs/dev output -json key_vault | jq -r .id)"
   principal="$(tofu -chdir=.tofu/envs/dev output -json licensing | jq -r .identities.app.principal_id)"
   for name in dotplus-smtp-host dotplus-smtp-username dotplus-smtp-password dotplus-smtp-from-email; do
     az role assignment create --role "Key Vault Secrets User" --assignee-object-id "$principal" \
       --assignee-principal-type ServicePrincipal --scope "$vault_id/secrets/$name"
   done
   ```
7. **Database roles.** As the Entra administrator, run [bootstrap-environment-databases.sql](../scripts/db/bootstrap-environment-databases.sql) using `app_dev_oid`/`mig_dev_oid` (`tofu output -json identities`) and `lic_app_dev_oid`/`lic_mig_dev_oid` (`tofu output -json licensing`):
   - Pass the exact principal name Azure returns — PostgreSQL can shorten long Entra names.
   - Connect with `psql` using an Entra access token (`az account get-access-token --resource https://ossrdbms-aad.database.windows.net --query accessToken -o tsv`), because password sign-in is disabled.
   - Remove any temporary operator firewall rule afterwards. A client IP missing from `allowed_ip_rules` manifests as a **connection time-out**, not a refusal.
8. **Pre-release checks.** From inside the Container Apps environment, verify each of the four DB identities signs into its own database and is refused by the other, internal HTTPS origins answer, each API signs with its vault keys, and a second Licensing API start reads a file written to its persistent key share.
9. **First release.** Enable `RELEASE_DEPLOYMENTS_ENABLED` and deploy per [Publish and deploy the applications](#publish-and-deploy-the-applications). After migrations finish, run [bootstrap-environment-databases.sql](../scripts/db/bootstrap-environment-databases.sql) a **second time** with `-v post_migration=true`, run [verify-dev-runtime-isolation.sql](../scripts/db/verify-dev-runtime-isolation.sql) as each runtime API identity, bootstrap the [first provider owner](../src/backend/licensing/README.md#first-provider-owner), and verify [signed channels](../docs/licensing-rollout.md#signed-channels) both ways.

## Operations

- **Licence enforcement switch.** Setting `Licensing__EnforcementEnabled` (`envs/dev/peer-signing.tf`) to `"false"` pauses activation of further shops without unlocking already-enforced shops ([licensing rollout](../docs/licensing-rollout.md#grants-ingress-and-switches)).
- **Catalogue publication.** `CataloguePublication__Mode = "Live"` confirms publication live in Sankrav Retail Admin with the Licensing Manager's enrolled TOTP code; no draft snapshot hashes are pinned in OpenTofu.
- **Audit WORM teardown, table rotator, and production lock.**
  - Azure exposes a `default` immutability policy on the `audit` container even before retention is enabled; OpenTofu updates it in place (`azapi_update_resource`), and removing the OpenTofu resource leaves the policy active in Azure. For an intentional Dev teardown of a nonempty `audit` container, delete the unlocked policy using its current ETag first.
  - Trigger the daily table rotator job on demand when tables need immediate creation or cleanup:

    ```bash
    az containerapp job start \
      --name intelibill-dev-audit-rotator \
      --resource-group "$AZURE_RESOURCE_GROUP"
    ```

  - **Production WORM lock (never in OpenTofu):** keep Dev unlocked so it stays rebuildable. In production, after setting `audit_retention_days = 2920` and verifying an append and read, lock the policy manually with its ETag (irreversible until all retention periods expire):

    ```bash
    etag="$(az storage container immutability-policy show \
      --account-name "$AUDIT_ACCOUNT" \
      --container-name audit \
      --resource-group "$AZURE_RESOURCE_GROUP" \
      --query etag -o tsv)"
    az storage container immutability-policy lock \
      --account-name "$AUDIT_ACCOUNT" \
      --container-name audit \
      --resource-group "$AZURE_RESOURCE_GROUP" \
      --if-match "$etag"
    ```

- **Firewall-only change.** Plan with `-target=module.database.azurerm_postgresql_flexible_server_firewall_rule.allowed` and inspect the saved plan for unintended dependency diffs.
- **Replacing the Container Apps environment.** Pause deployments, keep old egress IPs in `retained_container_apps_outbound_ips` alongside the new IPs until the new path is verified, then remove old rules in a reviewed plan.

## Sankrav Retail merchant hostname cutover

The hostname is opt-in. Leave `TOFU_DEV_MERCHANT_HOSTNAME` unset until the verified binding is imported. Preserve the existing resource group, Container Apps, databases, DNS delegation, Key Vaults, role names and state addresses. Renaming those identifiers can cause replacement or loss of access. The generic `domain_name` variable creates an Azure DNS zone and must stay unset for DotPlus.

1. Pause deployments and confirm that the merchant web revision is ready. Follow the [device recovery checklist](../docs/sankrav-retail-migration.md#release-sequence) before moving users. Resolve the web app ID, generated ingress FQDN and verification ID from the target subscription at runtime. Keep real values out of Git, logs and PRs.
2. In the existing DotPlus zone add a DNS-only CNAME for `retail` directly to the generated FQDN and a TXT for `asuid.retail` containing Azure's verification ID. Check both authoritative servers and a public resolver. Keep both records for renewal. Do not proxy or chain the CNAME.
3. Bind the new hostname on the merchant web app and request an Azure-managed certificate using CNAME validation. Verify the certificate's subject, provisioning status, SNI binding and public TLS chain. Keep the app running for issuance and monitor expiry and renewals around scheduled shutdowns. See [Azure managed certificates](https://learn.microsoft.com/azure/container-apps/custom-domains-managed-certificates).
4. Use an authorized operator session in a clean checkout with the same inputs as the deployment workflow, including the discovered egress addresses. Compare the active subscription, resource group and state account with the GitHub workflow variables. Use the Dev backend and its default workspace only. Initialize with the backend arguments above and `-reconfigure`. Verify the existing web app in state matches the live app ID. Never migrate stale local state to this backend.
5. Set `TF_VAR_merchant_hostname` privately to the verified bare hostname. Run the following from the repository root with `WEB_APP_ID` set to the confirmed ARM ID. Review the refreshed plan before importing. The only domain creation it proposes should be the existing binding. Do not apply that creation.

```bash
bash .tofu/scripts/check-merchant-hostname.sh "$AZURE_RESOURCE_GROUP" "$TF_VAR_merchant_hostname"
tofu -chdir=.tofu/envs/dev plan -refresh=true -lock=false
tofu -chdir=.tofu/envs/dev import 'azurerm_container_app_custom_domain.merchant[0]' \
  "${WEB_APP_ID}/customDomainName/${TF_VAR_merchant_hostname}"
tofu -chdir=.tofu/envs/dev plan -refresh=true
```

6. Keep Azure responsible for the certificate and renewal. Import only the hostname binding. Reject domain replacement, certificate removal, ingress drift, image changes, unexpected secret or role changes and any unrelated deletion. Check both the merchant identity links and the billing reminder links. The admin public origin stays separate. If the refreshed plan observes a stale computed domain list, reconcile it with a separately reviewed refresh-only plan before relying on CI.
7. Set the repository variable `TOFU_DEV_MERCHANT_HOSTNAME` to the verified hostname and use the combined release for the cutover. CI checks the live binding and HTTPS before and after infrastructure apply and after merchant releases. Verify a second refreshed plan has no unintended changes. Confirm mail sender labels, checkout, MFA, links and the new telemetry service in the dashboard.
8. Retire the former custom address only after confirming offline queues and old links are no longer needed. Remove the old DNS route before releasing the old binding. Recheck HTTPS and the refreshed plan. If reverting, keep the imported binding protected and revert the public link routing in a reviewed change. Clearing the input alone would plan a protected deletion.
