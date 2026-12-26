# Retail on the cluster

Retail runs on the k3s VM that all products share, at `20.207.103.206`. This folder holds its apps. "Platform" is the workflow
**Deploy Platform Dev** in Sankrav.Identity (environment `dev-platform`). "Release" is **Release Retail on k3s** here (environment
`dev-k3s`). Both show what they will do and then wait for the owner's approval.

| App | What it does | Good to know |
|---|---|---|
| `web` | Serves `retail.sankrav.com` and passes calls on to the API | `retail-receiver.sankrav.com` only takes Identity's signed messages |
| `api` | The merchant API with its background work | One copy only, because live updates expect it. So an update stops the old one first |
| `hsn-finder` | Looks up HSN codes and GST registrations for the API | One copy only, because it counts its limits per minute in memory |
| `audit` | Makes and deletes the daily tables of the audit search | Runs at 00:45 and 12:45 UTC. The API cannot make them itself |

The settings of the apps are in the files here. Their addresses, network rules, limits and lists of secrets are in
`infra/azure/platform/cluster/products/retail.yaml` of Sankrav.Identity. The database, vault, storage and identities are in
[`.tofu`](../../.tofu/README.md).

## Release

Use one commit on main for all steps. Its build must have succeeded and stored `image-digests-COMMIT`.

1. Platform, `check-database`, with the product `retail` and the full commit ID. It only reads. If it fails, stop.
   Only a database that is certainly new and empty has nothing to check yet. There, do step 2 first.
2. Platform, `migration`, with the same choices. Compare the commit, build and image that it shows, then approve. The version that still
   runs must work with the new migrations.
3. Release, `release`, with the same commit. It stops if the migration of that commit has not succeeded.

The release starts the HSN finder, API and Web, asks them for their pages, and then runs the audit job once. Retail is away for up to a
minute. Events and sign-out notices from Identity wait there and arrive a little later.

If an app does not start or does not answer, the versions from before come back by themselves. The database stays as it is. If only the
audit job fails, the apps keep running. It makes tables for three days ahead, so solve that before the last ones are used up.

To put an earlier version back, start Release with its commit. It needs no migration, but it must work with today's database.

## Checks

This must print `200 200 303 204 204`:

```bash
ask() { curl -sS --output /dev/null --write-out '%{http_code} ' "https://$1$2" "${@:3}"; }
ask retail.sankrav.com /
ask retail.sankrav.com /api/ping
ask retail.sankrav.com /api/identity/callback
ask retail-receiver.sankrav.com /internal/identity/events --head
ask retail-receiver.sankrav.com /internal/identity/backchannel-logout --head
echo
```

- `503` instead of `303` means that the API has no sign-in settings from Identity's Publisher yet.
- The two `204` only prove that the address answers. In Identity's Admin, no event for Retail may be waiting for long.
- After a larger change, also sign in on the web and in both mobile apps, open an invoice with a file, look up an HSN code and a GST
  number, and export a report. After half an hour, today's audit search must show new events.
- New Relic shows the API as `Sankrav.Retail.Api.Dev`. **Watch Platform Dev** in Sankrav.Identity asks `/api/ping` twice an hour.

As the owner, with the cluster login that the platform's guide describes:

```bash
kubectl get pods --namespace retail
kubectl logs deployment/api --namespace retail
kubectl logs job/audit-now --namespace retail
```

## Stop and start

- Release, `stop-all`, without a commit, removes all apps and the audit job. Retail is down until the next `release`.
- After a restart of the VM, the apps start by themselves.
- To stop releases, run `gh variable set K3S_RELEASES --body off`. With `on` they work again.

## Backup and restore

- **Database:** on `psql-sankrav-common-dev`, which Sankrav.Garage owns together with its backups. Other products use the same server, so
  arrange a restore with them.
- **Files of merchants and the audit trail:** in the storage accounts `stsankravretailfiles` and `stsankravretailaudit`, not on the VM.
- **Cluster and `/var/retail-keys`:** the platform saves both every day. These keys only protect sign-ins while they are under way. If
  they are lost, such a sign-in must be repeated, and nobody else is signed out, because sessions are signed by a key in the vault.
- **To restore them,** follow **Recover** in `infra/azure/platform/README.md` of Sankrav.Identity. The app with files is `retail/api`.

## Connection settings

| What | Where |
|---|---|
| Approval | Environment `dev-k3s`, with a required reviewer and only for `main`. Never give it an Azure identity |
| Way to the cluster | `K3S_API_URL` and `K3S_CA_CERT` in that environment, with the same values as in Sankrav.Identity |
| Tenant | The repository variable `AZURE_TENANT_ID` |
| Copying secrets | The output `cluster_secrets_client_id` of `.tofu/bootstrap` is `vault.clientId` in `cluster/products/retail.yaml` |
| Database | The server's firewall lets in `20.207.103.206`. The rule is in Sankrav.Garage |
| Sign-in to Azure | `.tofu/bootstrap/cluster-trust.tf` names the service accounts that may use Retail's identities |

These DNS records must stay:

| Name | Type | Target |
|---|---|---|
| `retail`, `retail-receiver` | A | `20.207.103.206` |
| `_acme-challenge.retail` | CNAME | `retail.acme.sankrav.com` |
| `_acme-challenge.retail-receiver` | CNAME | `retail-receiver.acme.sankrav.com` |

After a change of a secret in the vault, wait until the cluster has copied it. Then restart the apps that use it, for example with
`kubectl rollout restart deployment/api --namespace retail`.

### If the address or the client certificate changes

Identity sends events only to the address, and accepts only the certificate, that was approved for the server `retail-api-dev`. Until
the steps below are done, events and sign-out notices wait there. Retail itself asks Identity about each session at least every 5 minutes.

1. In Identity's Admin, request a **change** of the server `retail-api-dev`, even if only the address is different. "Renew" does not work
   then. A second operator compares the address or the certificate and approves.
2. Publish Retail again: the active registration that belongs to `retail-api-dev`. Sign in to Retail once when it asks for that. Only
   this step tells Identity's Worker the new address.
3. After a new certificate, restart the API.
4. End a session of yours in the Identity portal. Retail must follow within a minute. An event that failed several times can wait longer.

The approval and the client certificate also expire. Renew both before that.
