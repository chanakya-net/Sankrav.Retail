# Merchant backend

See [lock ordering, ledger and offline constraints](architecture_doc/architecture.md).

## Build, run, test

Run `python3 eng/bootstrap-packages.py` at the repository root before building to prepare the [Identity packages](../../../eng/identity-packages.md).
Run `dotnet` from `src/backend`, where `global.json` pins the SDK and the test runner:

```bash
dotnet build sankrav-retail/Sankrav.Retail.slnx
dotnet run --project sankrav-retail/Sankrav.Retail.Api

dotnet test --project tests/sankrav-retail/unit/Sankrav.Retail.Domain.Unit.Tests/Sankrav.Retail.Domain.Unit.Tests.csproj
dotnet test --project tests/sankrav-retail/unit/Sankrav.Retail.Application.Unit.Tests/Sankrav.Retail.Application.Unit.Tests.csproj
dotnet test --project tests/sankrav-retail/unit/Sankrav.Retail.Api.Unit.Tests/Sankrav.Retail.Api.Unit.Tests.csproj
../../scripts/dev/test-integration.sh                                     # Docker required
../../scripts/dev/test-integration.sh -- --filter-class '*SalesPostingTests'
```

Before publishing outside Docker, generate production handlers with
`DOTNET_ENVIRONMENT=Development dotnet run --project sankrav-retail/Sankrav.Retail.Api --no-launch-profile -c Release -- codegen write`.
Keep generated sources out of Git. Update the licence classification inventory in the integration suite when
changing endpoint or handler authority.

To rebuild Azure Table indexes from immutable archives, run
`dotnet run --project sankrav-retail/Sankrav.Retail.Api -- audit-rebuild-table --from-day yyyy-MM-dd`.
Optionally restrict by `--to-day` or `--shop <uuid>`.

## Local configuration traps

Put local secrets in ignored `Sankrav.Retail.Api/appsettings.Development.json`. Use the
[registration stack](../../../docs/licensing-rollout.md) for signed licensing channels.

- Test RLS as `sankrav_retail_app`, never the schema owner. Set `Database:MaxAutoPrepare=0` for
  transaction poolers without prepared statements.
- Keep relaxed rate limits, Azurite and disabled audit storage out of deployed environments.
- Treat `Licensing:EnforcementEnabled` as a one-way rollout. Switching it off pauses new activations
  but cannot unlock an already enforced shop.

## Migrations

Run `docker compose --profile full up` in `src/docker` for local migrations and grants. For manual work,
set the development database in private settings or `Database__*` variables and run from `src/backend`.

```bash
dotnet ef migrations add <Name> \
  --project sankrav-retail/Sankrav.Retail.Infrastructure \
  --startup-project sankrav-retail/Sankrav.Retail.Api

dotnet ef database update \
  --project sankrav-retail/Sankrav.Retail.Infrastructure \
  --startup-project sankrav-retail/Sankrav.Retail.Api
```

Deployed environments run migrations from `Dockerfile.migrate` ([Dev release procedure](../../../deploy/k3s/README.md#release)).

## Local Sankrav Account stack

Use a fresh Compose project and an empty merchant database. The credential cutover migration refuses
a database that already contains users. Start Identity with its publishing stack and obtain a private
Retail kit and the public issuer leaf certificate from the Identity operator. Keep them outside the
checkout. The kit provides the CA, the two edge key pairs and the workload key pair. The API collects
the active registration and its credentials from Publisher over mutual TLS.

Set the paths and a unique project name in the same shell. Run from the Retail root.

```sh
export RETAIL_IDENTITY_DIR=/absolute/path/to/retail-kit
export IDENTITY_CERT_FILE=/absolute/path/to/public-issuer-leaf.pem
export COMPOSE_PROJECT_NAME=retailsso SANKRAV_RETAIL_CONTAINER_PREFIX=retailsso RETAIL_ACCOUNT_STACK=1
export REGISTRATION_LOCAL_DIR="$HOME/.local/share/sankrav/$COMPOSE_PROJECT_NAME/registration"
python3 eng/bootstrap-packages.py
bash eng/verify-identity.sh
scripts/dev/start-registration-stack.sh config --quiet
scripts/dev/start-registration-stack.sh up -d --build
```

The local overlay expects the Identity clients and receivers networks. If the operator assigns different
network names or addresses, set `IDENTITY_CLIENTS_NETWORK`, `IDENTITY_RECEIVERS_NETWORK`, `RETAIL_PUBLIC_IP`
and `RETAIL_RECEIVER_IP` before starting. Keep the addresses distinct and within their attested ranges.
Reserve loopback HTTPS port 443 and keep the receiver private.

Before activation, check callback, join, logout return and private receiver probes with HEAD and no redirects.
Have the Identity operator register the workload and approve the client with profile, email and invitations
enabled. During the test window use the temporary Identity test account for ordinary sign-in with its
second factor. No shop is required. Wait for Publisher to confirm the sign-in, link delivery and account
closure before testing ordinary users. Keep the key ring writable and shared across API replicas.

On macOS, `scripts/dev/open-retail-local.command` opens https://retail.sankrav.test/login and Mailpit in
an isolated Brave profile. It maps both hostnames to loopback and trusts the two leaf public keys in that
profile. Set `IDENTITY_HTTPS_PORT` and `IDENTITY_MAIL_PORT` if the host-side ports differ from the local
publishing stack. Native devices need DNS, CA trust and the issuer on its original port. Set
`ANDROID_PACKAGE`, `ANDROID_CERT_SHA256` and `APPLE_APP_ID` for verified returns as described in the
[mobile setup](../../mobile/README.md).

For automated tests or an existing file-based registration, leave `Account:Publisher` empty and supply
the mounted credentials under `Account:SecretDirectory`. Mounted credentials alone cannot activate a new
client with Identity. Use `Account:AdmissionPaused` to pause admissions during recovery. Restore the
recovery epoch separately from the database and preserve business history on rollback.

After activation, run the browser smoke with synthetic mail at `@sankrav.test` in an isolated Chromium profile.

```sh
bun scripts/dev/test-retail-account.mjs
```

Repeat with `RETAIL_TEST_LEGACY_SESSION=1` for a pre-upgrade session. Both runs create synthetic shops.

### Recovery and monitoring

Alert on increases in the Account quarantine and failed invitation counters, sustained event lag, stale
status calls or persistent worker backlogs. A conflicting event or an unrecoverable gap blocks access
and triggers a bounded session sweep. Pause admissions, compare the cursor and stored event IDs with the
provider and resolve the conflict at the source. Confirm the provider can replay the missing range.
After all bound sessions are revoked, use a privileged connection to the merchant database.

```sh
psql -v issuer="$VERIFIED_ISSUER" -v last_good_position="$VERIFIED_CURSOR" -f scripts/dev/recover-account-stream.sql
```

Require one returned row. Check the worker catches up and both flags clear before resuming admissions.
If the stream returns to quarantine, keep admissions paused and restore the missing history. Never
advance the cursor by hand or reactivate old sessions.

### Hosted cutover

Hold the Retail merge until the target has a fresh merchant database, the Account registration,
separate secret mounts and shared key ring, private receiver and public edge. Use the [Retail Dev bootstrap](../../../.tofu/README.md#first-deployment)
and confirm Publisher activation before enabling hosted sign-in. Validate verified links with the release signing identities before
distributing apps. The local overlay is only for development.
