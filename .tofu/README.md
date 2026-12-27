# Sankrav Retail Dev

This folder describes what Retail uses in Azure: the resource group `Sankrav-dev-Retail`, the state storage, identities and their
permissions, the vault, and the storage for merchants' files and the audit trail. The apps run on the shared cluster, see
[Retail on the cluster](../deploy/k3s/README.md). The database server belongs to the Common configuration in Sankrav.Garage. Read
[the ownership and access rules](architecture_doc/architecture.md) before a first deployment.

| Folder | What it holds | State |
|---|---|---|
| `bootstrap` | Resource group, state storage, GitHub identities, custom roles, and the cluster's trust and access to secrets | `tfstate` |
| `envs/dev` | App identities, vault, storage accounts and their permissions | `tfstate-dev` |

**No workflow plans or applies this.** The owner does both by hand. A pull request only runs the local checks below.

The retired `id-retail-infra-dev` has no roles or federated credentials. The old `dev-infra` subject cannot
apply infrastructure. Keep its IDs for inventory. Use your own approved, temporary container access for manual
plans and remove it afterward. For recovery, review the exact permission needed and its expiry before granting
access. Reverting the retirement would restore broad resource group and role administration rights.

## Local checks

Run from the repository root with the CLI pinned in [the version file](.opentofu-version).

```bash
python3 eng/bootstrap-packages.py
bash eng/verify-identity.sh
bash .github/scripts/test-delivery-contracts.sh
bash .tofu/scripts/test-retail.sh
```

The last command works in a temporary directory with the backend disabled. Its tests use mock providers. To try the real migration
bundle against a disposable PostgreSQL, build the migration Dockerfile and pass its local image tag to
`bash .github/scripts/tests/retail-migration.test.sh`. That test simulates the lookup of Entra principals.

## Plan and apply

Use a clean checkout of main. Keep real variables, state and plans outside Git and logs. The account needs access to the state's blobs
and may manage resources and role assignments.

1. Copy `terraform.tfvars.example` of the folder to `terraform.tfvars` and fill it in. **Use the values that were applied before.** For
   `envs/dev` they are in these repository variables, and an empty value there means that the setting stays out:

   | Setting | Repository variable |
   |---|---|
   | `key_vault_name` | `TOFU_DEV_KEY_VAULT_NAME` |
   | `secret_officer_object_ids` | `TOFU_SECRET_OFFICER_OBJECT_IDS` |
   | `hsn_ai_endpoint`, `hsn_ai_model` | `TOFU_DEV_HSN_AI_ENDPOINT`, `TOFU_DEV_HSN_AI_MODEL` |
   | `alert_email` | `TOFU_RETAIL_ALERT_EMAIL` |

   Without them, a plan would take permissions away.
2. In the folder, connect to its state:

   ```bash
   tofu init -backend-config="subscription_id=$AZURE_SUBSCRIPTION_ID" \
     -backend-config="resource_group_name=$AZURE_RESOURCE_GROUP" \
     -backend-config="storage_account_name=$AZURE_STATE_STORAGE_ACCOUNT_NAME"
   ```

3. Run `tofu plan -out=FILE` with a file outside the checkout, and read all of it. Stop if it deletes or replaces an identity, a vault,
   a storage account, a share or a permission that you did not mean to change.
4. Run `tofu apply FILE`, then delete the file. A second plan must show no change.

The first plan of `envs/dev` after the move to the cluster removes what is left of the former hosting. It may delete only the role
assignment `retail_keys_smb`, role assignments on apps that no longer exist, and entries that exist only in the state.

## First deployment

1. **Bootstrap.** Check the subscription, the registered resource providers and the quota. In a private copy without `backend.tf`, plan and
   apply `bootstrap` with local state. Give your account access to the state's blobs. Put `backend.tf` back, run `tofu init -migrate-state`
   with the options above, and check the remote state before you delete the copy. `cluster-trust.tf` and the
   output `cluster_secrets_client_id` look up what step 2 creates, so leave both out until then.
2. **Foundation.** Apply `envs/dev`. Note the principal IDs from `tofu output -json identities`. Then put `cluster-trust.tf` and its output
   back, and plan and apply `bootstrap` again, now with the remote state.
3. **Database.** The Common owner adds `sankrav_retail` and lets in the cluster's address, `20.207.103.206`. Never replace the entries of
   other products or open the server to all of Azure. Check the connection limits. Release no other product until access for PUBLIC is
   revoked. As the Entra administrator, connect to `postgres` with a verified certificate and run
   [the bootstrap SQL](../scripts/db/bootstrap-environment-databases.sql) with `-v app_dev_oid=... -v mig_dev_oid=...`. Remove any
   temporary firewall rule. Stop if the check of roles or isolation fails.
4. **Secrets.** Enter the values that `cluster_secrets` in [`cluster-trust.tf`](bootstrap/cluster-trust.tf) lists. Make an own RSA client
   certificate with clientAuth for Retail. Store its certificate and key as PEM in `retail-publisher-client-certificate` and
   `retail-publisher-client-private-key`. Give Identity only the fingerprint and the public details. Never reuse a local kit.
5. **Cluster.** Set up what [Connection settings](../deploy/k3s/README.md#connection-settings) lists. Then run Platform with `rules` and
   `products`, and make the first [release](../deploy/k3s/README.md#release).
6. **Identity.** Follow the next part.

## Identity activation

Register the product `retail`, the workload `retail-api-dev` and the confidential client `retail-web-dev` with the Identity operator. Use
the origins in [the API's settings](../deploy/k3s/api.yaml) and the paths in
[the hosted API](../src/backend/sankrav-retail/Sankrav.Retail.Api/Account/AccountHosting.cs). Enable profile, email and invitations with
the standard OpenID flow. No files with registration secrets belong next to Publisher.

Check the server and application approvals with the Identity operators, run Publisher's checks of the addresses, publish, and activate for
testing. Before that, the website and the delivery addresses must answer while a sign-in is not available. Use the temporary test user
and its second factor. Before switching to Live, confirm a real Retail session, the smoke report, the acknowledged link and the delivery
of a closure.

For signed mobile builds, use the [staging configuration](../src/mobile/README.md) with the approved Retail host and the matching package,
certificate fingerprint and Apple app identifier. Check both well-known association documents and both return links on signed devices.

## Recovery

Purge protection is permanent. Recover a deleted vault or secret within 7 days. Its name stays reserved during recovery. The platform bootstrap exports vault access events separately from the merchant audit trail. The state storage keeps older versions and deleted files for 30 days. For paused admissions or
quarantined events, follow the [Account recovery procedure](../src/backend/sankrav-retail/README.md). The audit container's retention policy
is unlocked in Dev. Locking it is a manual step for production only, because a locked policy can never be shortened or removed.
