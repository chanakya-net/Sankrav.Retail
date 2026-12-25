# Move Retail from Container Apps to the cluster

"Old" is Azure Container Apps, "new" is the cluster. Both use the same database, vault, file storage and addresses, so sessions, files and
the mobile apps keep working on either side. The owner does every step. "Platform" is the workflow **Deploy Platform Dev** in
Sankrav.Identity (environment `dev-platform`), "Release" is **Release Retail on k3s** here (environment `dev-k3s`). Both show what they
will do and then wait for approval.

| Part | Expected interruption |
|---|---|
| Preparation and rehearsal | None |
| Switch: the site and the apps | None planned. Both sides answer while DNS changes. A sign-in that starts on one side and ends on the other must be repeated |
| Switch: events and sign-out notices from Identity | From the DNS change of `retail-receiver` until Retail is published again, about 20 minutes. They wait at Identity and arrive late, not never. Retail itself asks Identity about each session at least every 5 minutes |
| Later releases | Up to a minute, because the old API stops before the new one starts |

The keys in `/var/retail-keys` only protect sign-ins while they are under way. Sessions are signed by a key in the vault. So the cluster
starts with new keys, and nothing is copied.

## Where both sides could act

| Part | What happens with two | What prevents it |
|---|---|---|
| API: account work, exports, GST scans | Safe: the database gives each piece of work to one copy | Only from the rehearsal until the old API stops |
| API: copying audit events to storage, every 15 minutes | Both may copy the same event. It is then in the file twice, with the same ID. Nothing is lost | The same. Keep this time short |
| API: live updates | A user on one side does not see changes from the other side until the page loads again | The same |
| HSN finder | Each side counts its own limits per minute, so up to twice as many paid requests are possible | The same |
| Audit tables | Both make and delete the same tables. Safe | The new job runs half an hour after the old one |
| Settings from Publisher | Both load the same registration. Safe | Nobody publishes Retail until the switch says so |
| Migrations | Two workflows could change the database | `deploy-dev.yml` is off from the preparation on |
| Old release workflow | It would change or start the old apps | The same |
| A restored or restarted VM | It starts the new apps again, even after going back | Harmless while DNS leads to the old side. `stop-all` ends it |

## Commands for the old side

Run them in Bash, in a checkout of this repository. An error is never proof that something stopped.

```bash
group=Sankrav-dev-Retail
new_address=20.207.103.206
apps="$(az group show --name "$group" --query id --output tsv)/providers/Microsoft.App/containerApps"
old_address=$(az containerapp show --resource-group "$group" --name ca-retail-web-dev --output tsv \
  --query properties.configuration.ingress.fqdn)
echo "${old_address:?}"
old() { az rest --method post --url "$apps/ca-retail-$1-dev/$2?api-version=2026-07-01"; }
state() {
  az containerapp show --resource-group "$group" --name "ca-retail-$1-dev" --query properties.runningStatus --output tsv
  az containerapp revision list --resource-group "$group" --name "ca-retail-$1-dev" --all \
    --query "[].[name, properties.replicas]" --output tsv
}
# Asks one side, whatever DNS says. Must print 200 200 303 204 204.
answers() {
  ask() { curl -sS --output /dev/null --write-out '%{http_code} ' --connect-to "$1:443:$2:443" "https://$1$3" "${@:4}"; }
  ask retail.sankrav.com "${1:?}" /
  ask retail.sankrav.com "$1" /api/ping
  ask retail.sankrav.com "$1" /api/identity/callback
  ask retail-receiver.sankrav.com "$1" /internal/identity/events --head
  ask retail-receiver.sankrav.com "$1" /internal/identity/backchannel-logout --head
  echo
}
open_runs() {
  gh api --paginate "repos/{owner}/{repo}/actions/workflows/$1/runs?per_page=100" \
    --jq '.workflow_runs[] | select(.status != "completed") | "\(.id) \(.status)"'
}
old_migrations() {
  az containerapp job execution list --resource-group "$group" --name caj-retail-migrate-dev --output tsv \
    --query "[].[name, properties.status, properties.startTime]"
}
```

`old api stop` stops an app and `old api start` starts it. The names are `web`, `api` and `hsn`. An app is stopped when `state api`
prints `Stopped` and every revision has 0 replicas.

## Preparation

1. **Identity moves first.** Start only when its own switch is finished and stays. The new API gets its sign-in settings from
   `https://identity-publisher.sankrav.com`, and the switch publishes Retail again.
2. Prepare Garage and Retail together, because Platform, `products`, sets up every product in Sankrav.Identity, Garage first. It fails
   while one of them lacks its vault identity or its DNS records. So do steps 1 to 3 of **Preparation** in `deploy/k3s/README.md` of
   Sankrav.Garage too. If only Retail is ready, merge only its file in `cluster/products`.
   For Retail, apply `.tofu/bootstrap` and put its output `cluster_secrets_client_id` into
   `infra/azure/platform/cluster/products/retail.yaml` of Sankrav.Identity with a pull request.
3. The database server `psql-sankrav-common-dev` must let in `20.207.103.206`. Step 2 of Garage's preparation adds this rule once for both.
   If it is there already, a new plan shows no change.
4. Add two DNS records. They let the cluster get its certificate before the move, and stay for good:

   | Name | Type | Target |
   |---|---|---|
   | `_acme-challenge.retail` | CNAME | `retail.acme.sankrav.com` |
   | `_acme-challenge.retail-receiver` | CNAME | `retail-receiver.acme.sankrav.com` |

5. Write down the DNS records of `retail` and `retail-receiver`: type, target, proxy setting and time to live. If the time to live is
   longer than 300 seconds, change it to 300 and wait as long as the old value.
6. Create the environment `dev-k3s` in this repository, with a required reviewer and only for `main`. Give it the variables
   `K3S_API_URL` and `K3S_CA_CERT` with the same values as in Sankrav.Identity, and never an Azure identity. Then
   `gh variable set K3S_RELEASES --body on`.
7. Turn the old release workflow off with `gh workflow disable deploy-dev.yml`. Cancel the runs that wait for approval, and let one that
   already changes something finish. Go on when `open_runs deploy-dev.yml` prints nothing and `old_migrations` shows none that runs.
8. Choose a commit on main whose build has succeeded and stored `image-digests-COMMIT`. Everything below uses this one commit.
9. Platform, `rules`, then `products`. It ends when all four addresses of Garage and Retail have a certificate and the secrets are copied.
10. Platform, `check-database`, with the product `retail` and the commit. It only reads.
11. Platform, `migration`, with the same choices. The old version works with the new migrations: they add indexes and allow old sign-in
    evidence to be deleted.

## Rehearsal without public traffic

Do it on the day of the switch, because from here on both sides work. Nobody publishes Retail yet.

1. Release, `release`, with the commit. It starts the HSN finder, API and Web, asks them for their pages at the VM's own address, and
   then runs the audit job once. If only the audit job fails, solve that first: the API cannot make tomorrow's tables itself.
2. `answers "$old_address"` and `answers "$new_address"` must both print `200 200 303 204 204`.
3. Add `20.207.103.206 retail.sankrav.com` to `/etc/hosts` on your computer and restart the browser. You must still be signed in. Sign
   out and in again. Open an invoice with a file, upload one, and look up an HSN code and a GST number.
4. Remove the line and restart the browser. The new sign-in must work on the old side too.

If you stop here, do steps 1 and 5 to 7 of **Going back**.

## Switch

Arrange the second operator of Identity's Admin first. Without that person's approval, events from Identity stay blocked.

1. `answers "$new_address"` must print `200 200 303 204 204`. At the DNS provider, replace the `CNAME` of `retail` with an `A` record for
   `20.207.103.206`, with 300 seconds and without the proxy.
2. Wait until `dig +short retail.sankrav.com @1.1.1.1` and `@8.8.8.8` show only the new address, and then 10 more minutes. Sign in on the
   web, and in the Android and the iOS app. If something is wrong, go back now: events from Identity still reach the old side.
3. Do the same with `retail-receiver`. **From here on, Identity refuses to send events,** because it sends them only to the address that
   was approved for this server.
4. When `dig` shows only the new address for `retail-receiver` too, open Identity's Admin. Request a **change** of the server
   `retail-api-dev` without changing its fields. "Renew" does not work, because the addresses are different. A second operator approves
   it and compares the address: `20.207.103.206` for both.
5. Publish Retail again in Admin: the active registration that belongs to `retail-api-dev`. Sign in to Retail once when it asks for that.
   Only this step tells Identity's Worker the new address.
6. Sign out in another product, or end a session of yours in the Identity portal. Retail must follow within a minute. In Admin, no event
   for Retail may be waiting any more. An event that failed several times can wait longer until its next attempt. A `204` from `answers`
   does not prove any of this.
7. `old web stop`, `old api stop` and `old hsn stop`. Check each with `state`.

## Checks after the switch

- Export a report and download it. Only now is it certain that the new side made it.
- New Relic shows new data from `Sankrav.Retail.Api.Dev` and no new kind of error.
- After half an hour, today's audit search shows new events.
- Add `https://retail.sankrav.com/api/ping` to `infra/azure/platform/watch/addresses.txt` in Sankrav.Identity. Unlike
  `/health/live`, it also fails when only the API is down.

Keep the stopped apps until you no longer want to go back, and `deploy-dev.yml` off for good. The old audit job may keep running until
then. The old Publisher of Identity must keep running too, because the old API cannot start without it. Release it only when you give up
going back.

## Going back

This works as long as the database fits the old version, the old Publisher still runs, and the old certificate is valid. It ends on
23 June 2027 and is renewed only while DNS leads to the old side. Leave out the steps for parts that you had not reached.

1. Cancel the runs of `release-k3s.yml` that wait for approval, and let one that already changes something finish.
2. `old hsn start`, `old api start` and `old web start`. Go on when `answers "$old_address"` prints `200 200 303 204 204`.
3. Put the old DNS records of `retail` and `retail-receiver` back as you wrote them down. Wait until `1.1.1.1` and `8.8.8.8` show the old
   target for both, and then 10 more minutes. Sign in once more.
4. Only if you had requested the change of `retail-api-dev` in Admin:
   - Not approved yet: withdraw the request. Nothing else changed.
   - Approved: request a **change** again without changing the fields. The second operator compares the address with
     `dig +short "$old_address"` and approves. Publish Retail again and sign in when it asks for that.

   Then do step 6 of **Switch**. If Retail had been published with the new address, Identity's events wait until this step is done.
5. Release, `stop-all`. The job **Release after approval** must have succeeded, not been skipped.
6. `gh variable set K3S_RELEASES --body off`.
7. `gh workflow enable deploy-dev.yml`.

If the new side still works, nobody notices more than on the way there. If it does not, Retail is down until step 3 has reached everyone.

If the VM does not answer, do steps 2 and 3 at once. Identity is down too, so `/api/identity/callback` may print `503`: do not wait for its
`303`. New sign-ins, Admin and events work only after Identity is back, see **Going back** in its own `deploy/k3s/README.md`. A VM that
is back starts the new apps again, so do step 1 and steps 5 to 7 right away. Then do step 4.
