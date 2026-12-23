# Sankrav Retail Dev

The Retail deployment uses `Sankrav-dev-Retail` and its own state. The separate Common configuration owns PostgreSQL. Read [the ownership and access rules](architecture_doc/architecture.md) before a first deployment. Use a clean checkout. Never reuse a backend cache, saved plan or variable file from a previous environment.

## Local checks

Run from the repository root with the CLI pinned in [the version file](.opentofu-version).

```bash
bash eng/verify-identity.sh
bash .github/scripts/test-delivery-contracts.sh
bash .tofu/scripts/test-retail.sh
```

The last command initializes providers in a temporary directory with the backend disabled. Tests use mock providers. To exercise the real migration bundle against disposable PostgreSQL, build the migration Dockerfile and pass its local image tag to `bash .github/scripts/tests/retail-migration.test.sh`. The test simulates the Entra principal lookup.

## First deployment

Keep `RELEASE_DEPLOYMENTS_ENABLED` off until the initial rollout is verified. Review each saved plan before applying it. Keep real variables, state, plans, private keys and test accounts outside Git and logs.

1. **Bootstrap.** Select the intended subscription and confirm provider registration and quota. Start with [bootstrap inputs](bootstrap/terraform.tfvars.example). In a private copy without `backend.tf`, initialize locally, plan and apply the bootstrap root. Use the subscription operator with resource and RBAC administration permissions. Grant the operator blob data access for state. Restore `backend.tf` and run `tofu init -migrate-state` using the backend options below. Verify the remote bootstrap state before removing the temporary copy.
2. **Build.** Run Build on the merged main commit. Confirm the four scanned GHCR digests, anonymous pulls and matching release manifest. Use its `images` object for `initial_images` in the [Dev inputs](envs/dev/terraform.tfvars.example). Keep it stable. A first install must use reviewed Retail images. Later plans discover the live app images.
3. **Foundation.** Initialize `envs/dev` with fresh state. For the first apply only, target `module.workload_identities`, `module.key_vault` and `module.environment_infrastructure.azurerm_container_app_job.migrate`. This also creates the Container Apps environment. Record the principal IDs from `tofu output -json identities` and outbound IPv4s from the migration job. Verify they are populated. Reconcile a full plan after the staged applies.
4. **Common handoff.** The Common operator adds `sankrav_retail` alongside existing databases and merges Retail's exact outbound addresses into `application_outbound_ips.retail`. Never replace Garage's entries or open the server to all Azure. Check connection limits across products. Avoid concurrent product releases until PUBLIC access is revoked. As the Common Entra administrator, connect to `postgres` on the Common server with TLS verification and run [bootstrap SQL](../scripts/db/bootstrap-environment-databases.sql) with `-v app_dev_oid=... -v mig_dev_oid=...` using principal IDs. Remove any temporary operator IP rule. Stop if the role mapping or isolation check fails.
5. **Migrate.** Start `caj-retail-migrate-dev` with the initial reviewed migration image. Wait for the execution to succeed, including restricted runtime grants. The API never migrates at startup.
6. **Secrets.** Populate the dedicated vault using the approved operator. Supply SMTP, outbox encryption, HSN, GST provider and telemetry values referenced by [mail](envs/dev/mail.tf), [HSN](envs/dev/hsn-finder.tf) and [Dev variables](envs/dev/variables.tf). Generate a dedicated RSA client certificate with clientAuth for the Retail workload. Store the separate PEM certificate and private key under the names in [Account configuration](modules/environment-infrastructure/account.tf). Give Identity only the certificate fingerprint and public registration details. Never reuse a local kit.
7. **Applications.** Apply a reviewed full Dev plan with `merchant_hostname` empty. Confirm both API ports, HTTPS API proxy, writable key share, verified ingress CIDRs, no public API or HSN ingress, and healthy revisions. Reconcile the complete `tofu output -json postgres` address set with Common. Confirm database connectivity from the API and migrator.
8. **DNS and TLS.** In DotPlus point `retail` and `retail-receiver` directly at the web FQDN. Use the verification value from `tofu output -json dns` for the corresponding `asuid` TXT records. Verify both resolve to the intended IPv4 destination without redirects or IPv6 records. Leave other records unchanged. Set `merchant_hostname` to `retail.sankrav.com`, review and provision the managed certificates. If Azure requires initial manual hostname binding, bind each issued certificate with SNI and import each binding into `azurerm_container_app_custom_domain.merchant["<label>"]` before a full refresh. AzureRM's uploaded certificate argument cannot represent the managed certificate IDs. Verify a second plan and run `bash .tofu/scripts/check-merchant-hostname.sh Sankrav-dev-Retail retail.sankrav.com`.
9. **Identity activation.** Follow the sequence below. Enable routine deployment only after successful activation, a clean refreshed plan, and configured environment approvals.

For both roots, supply these backend options to `tofu init` from the relevant directory. Each root declares its own blob and container.

```bash
tofu init -backend-config="subscription_id=$AZURE_SUBSCRIPTION_ID" \
  -backend-config="resource_group_name=$AZURE_RESOURCE_GROUP" \
  -backend-config="storage_account_name=$AZURE_STATE_STORAGE_ACCOUNT_NAME"
```

## Identity activation

Register product `retail`, workload `retail-api-dev` and confidential client `retail-web-dev` with the Identity operator. Use the exact origins and paths in [the Account configuration](envs/dev/account.tf) and [the hosted API](../src/backend/sankrav-retail/Sankrav.Retail.Api/Account/AccountHosting.cs). Enable profile, email and invitations with the standard OpenID flow. Allow the SDK to complete its long poll. No static registration secret files should accompany Publisher mode.

Verify the server and application approvals with the Identity operators, run Publisher's reachability checks, publish and activate for testing. Before activation, the web and delivery probes must work while ordinary sign-in returns unavailable. Use the temporary test user and its second factor. Confirm real Retail session issuance, smoke report, link acknowledgement and closure delivery before switching to Live. Reapprove on IP or certificate changes and renew approval before expiry. Restart the API after certificate rotation.

For signed mobile builds use the existing [staging configuration](../src/mobile/README.md) with the approved Retail host and matching package, certificate fingerprint and Apple app identifier. Confirm both well-known association documents and exercise both return links on signed devices. Keep the local development hosts for offline development.

## Publish and deploy the applications

Configure immutable repository OIDC subjects and required reviewers on `dev-infra` and `dev`. Use the three bootstrap client outputs for `AZURE_CLIENT_ID_PLAN`, `AZURE_CLIENT_ID_INFRA` and `AZURE_CLIENT_ID_DEPLOY`. Set `AZURE_TENANT_ID` and the backend variables above. Match the identifiers and JSON inputs in [the plan workflow](../.github/workflows/infra-plan.yml) to the reviewed Dev variables, including the initial image map. Keep optional signed mobile links and proxy networks consistent. An empty alert email disables Azure restart notifications. Set `GHCR_PUBLIC` and `RELEASE_DEPLOYMENTS_ENABLED` to true only after verification.

Run Infra and App Deployment manually on main. Full delivery verifies a complete Build for the dispatch commit before infrastructure review. Infrastructure-only runs review the plan digest. App-only runs allow a selection from verified main builds. Selecting the API includes its migration. Review digests and commit differences before approving. Failed rollout checks attempt to restore previous images in reverse order. Database changes and infrastructure remain applied.

For recovery, keep the previous images compatible with the migrated schema. Preserve the Retail key share. Follow the [Account recovery procedure](../src/backend/sankrav-retail/README.md) for paused admissions or quarantined events. Inspect telemetry for delivery lag and rejected registrations. Confirm a real login after changes to Identity, DNS or certificates.
