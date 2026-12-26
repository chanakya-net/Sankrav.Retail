# Retail on the cluster

Retail runs on the k3s VM that all products share, at `20.207.103.206`. This folder holds its apps. "Release" is the
workflow **Release Retail** here. It shows what it will do and then waits for the owner's approval (environment `dev-k3s`).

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

1. Open **Actions**, **[Release Retail](https://github.com/chanakya-net/Sankrav.Retail/actions/workflows/release-k3s.yml)**, **Run
   workflow**. **Release newest version** is already chosen.
2. Read what runs now, what will run and what is new. Then approve.

It takes the newest build of main. If that build still runs, it waits. If the build failed, it stops. After the approval it updates the
database first, and does not touch the apps if that fails. Then it starts the HSN finder, API and Web, asks them for their pages, and runs
the audit job once. Retail is away for up to a minute. Events and sign-out notices from Identity wait there and arrive a little later.

If an app does not start or does not answer, the versions from before come back by themselves. If only the audit job fails, the apps keep
running. It makes tables for three days ahead, so solve that before the last ones are used up.

**To go back,** choose **Roll back to previous version** on the same page. It puts back the images and settings from before the last
release. It goes one version back, and only a new release makes another one possible.

**Every database change must also work with the version that runs when it is released,** because a rollback leaves the database as it is.
Remove a column or table only when the version that runs no longer uses it. If a release updates the database and then fails, only the
version that runs stays saved, because an older one may not fit the database any more.

`release-lib.sh`, `prepare-release.sh`, `find-images.sh` and `github-token.sh` are copies. The originals and their tests are in
`infra/azure/platform/cluster` of Sankrav.Identity, so correct a mistake in every copy.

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

- **Maintenance - stop everything** removes all apps and the audit job. Retail is down until **Maintenance - start again**, which starts the
  version that ran last.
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
| Way to the cluster | `K3S_API_URL` and `K3S_CA_CERT` in that environment, with the same values as in Sankrav.Identity, plus [private Kubernetes access](#private-kubernetes-access) |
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

## Private Kubernetes access

Use the usual release or rollback from main. The approved job in `dev-k3s` uses peer `10.250.64.13/32`. Keep `K3S_API_URL` public for HTTPS probes and TLS identity. Keep `K3S_CA_CERT` unchanged.
The operator registers the peer first, sets the environment secret `WG_PRIVATE_KEY` and variable `WG_SERVER_PUBLIC_KEY`,
then selects `K3S_PRIVATE_API_URL=https://10.250.64.1:6443` last. Keep both new variables at environment level only. Only Kubernetes traffic takes the tunnel.
Private releases require a main ancestor whose release script, library and token helper match the dispatch revision.
If they differ, review and build a compatible version. Rollback uses main scripts with saved settings and images.
Approve only trusted application commits. Scripts on this sudo-enabled runner could read the active peer key.
Revoke it if exposure is suspected. Check the peer registration and environment settings before approval because a failed release login can mark history as interrupted.

Each approved job checks the private connection and cluster identity before making changes.
If it fails, check the peer mapping, UDP 51820, handshake and certificate. There is no automatic retry over the public route.
Missing private settings stop the job before migrations or deployment. Pause releases and repair the tunnel.
Never rerun a historical workflow. Follow the [platform recovery guide](https://github.com/chanakya-net/Sankrav.Identity/tree/main/infra/azure/platform/wireguard).
