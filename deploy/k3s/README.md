# Retail on the cluster

For shared cluster changes see `infra/azure/platform/cluster/products/retail.yaml` in Sankrav.Identity.
For Retail resources see [the infrastructure guide](../../.tofu/README.md).

## Release

In [Release Retail](https://github.com/chanakya-net/Sankrav.Retail/actions/workflows/release-k3s.yml),
choose **Run workflow** and **Release newest version**. Compare the proposed main build with the running
version before approval. Allow up to a minute of downtime and delayed Identity events and sign-outs.

**Migrations must work with the running version.** Rollback leaves the database unchanged. Drop columns
or tables only after the running version stops using them. If migration succeeds but deployment fails,
older versions may no longer be safe.

If an app fails to start or respond, check that the previous version returned automatically.
For manual recovery choose **Roll back to previous version** once per release. If only the audit job fails,
the apps stay up. Fix it before the three days of prepared tables run out.

Fix `release-lib.sh`, `prepare-release.sh`, `find-images.sh` and `github-token.sh` in
`infra/azure/platform/cluster` of Sankrav.Identity and update every copy.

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

Choose **Maintenance - stop everything** for downtime and **Maintenance - start again** to resume the last
version. A VM reboot alone restarts the apps. Pause releases with `gh variable set K3S_RELEASES --body off`
and use `on` to resume.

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
