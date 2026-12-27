# Sankrav Retail Licensing API

- Design, lock orders, Wolverine DI rules, and security invariants: [architecture_doc/architecture.md](architecture_doc/architecture.md)
- Running both services together (local stack, `.env.registration/` keys, signed channels): [docs/licensing-rollout.md](../../../docs/licensing-rollout.md)

## Build, run, test

From the repository root, run `python3 eng/bootstrap-packages.py` before tests that start the merchant host.
Run these commands from `src/backend`.

```bash
dotnet build licensing/Sankrav.Retail.Admin.slnx
dotnet run --project licensing/Sankrav.Retail.Admin.Api
dotnet test --project tests/licensing/unit/Sankrav.Retail.Admin.Domain.Unit.Tests/Sankrav.Retail.Admin.Domain.Unit.Tests.csproj
dotnet test --project tests/licensing/unit/Sankrav.Retail.Admin.Application.Unit.Tests/Sankrav.Retail.Admin.Application.Unit.Tests.csproj
dotnet test --project tests/licensing/unit/Sankrav.Retail.Admin.Api.Unit.Tests/Sankrav.Retail.Admin.Api.Unit.Tests.csproj
../../scripts/dev/test-integration.sh --licensing                        # Docker required (starts licensing + merchant hosts)
../../.github/scripts/test-licensing-startup-without-handlers.sh          # source-only process startup check
../../scripts/dev/test-integration.sh --licensing -- --filter-class '*OwnerBootstrapTests'
```

- For a fast API unit run skipping explicit timeout probes, pass `--filter-not-trait Category=Timing` to `Sankrav.Retail.Admin.Api.Unit.Tests` (run the full suite before finishing).
- Before publishing outside Docker, run
  `dotnet run --project licensing/Sankrav.Retail.Admin.Api --no-launch-profile -c Release -- codegen write`.
- **Rebuild before using `dotnet test --no-build` after the integration script.** The generated API assembly
  left in `bin/` can invalidate the missing-handler startup check.

## Runtime configuration traps

Use `scripts/dev/start-registration-stack.sh` for local TLS, signed channels and private registration keys.
For manual setup, observe the following constraints.

- Disable automatic preparation with `LicensingDatabase:MaxAutoPrepare=0` behind incompatible poolers.
  Keep a persistent session for billing notifications. On Azure enable Entra authentication without a
  password, use the managed identity's PostgreSQL role and check `ManagedIdentityClientId` before `AZURE_CLIENT_ID`.
- Supply a 32-byte base64 `AdminSessions:SigningKey` and configure `AdminMfa:ActiveKeyId` and `AdminMfa:Keys:<id>`.
  Keep every referenced key during rotation. Share `AdminBootstrap:DataProtectionKeyDirectory` across replicas.
- Isolate captured mail, catalogue fixtures and simulated payments to Development or Testing. Use the enrolled
  operator's current TOTP for live publication.
- Explicitly configure `Payments:Razorpay:Methods`. Check merged arrays after applying overrides.
  Keep `ReceivingAccountId`, the 32-byte `ReferenceKey` and the Data Protection ring stable across manual
  payment configuration changes so old references and retries still verify.

## Migrations

The local Docker stack applies migrations and runtime grants on `up`. **Every `dotnet ef` command — including `migrations add` — requires `LicensingMigrationDatabase__*` environment variables**. Run it from `src/backend`:

```bash
export LicensingMigrationDatabase__Host=localhost \
  LicensingMigrationDatabase__Database=sankrav_retail_licensing_dev \
  LicensingMigrationDatabase__Username=sankrav_retail_licensing_migrator \
  LicensingMigrationDatabase__Password=sankrav_retail_licensing_migrator_password

dotnet ef migrations add <Name> \
  --project licensing/Sankrav.Retail.Admin.Infrastructure \
  --startup-project licensing/Sankrav.Retail.Admin.Api \
  --context LicensingDbContext
```

## First provider owner

There is no public sign-up. After migration, an operator with the migrator login issues a one-time, short-lived setup proof for an independently verified email and delivers it out of band to `/auth/bootstrap`:

```bash
# Local registration stack:
scripts/dev/start-registration-stack.sh prepare-owner "$VERIFIED_EMAIL" "$ATTESTATION_REFERENCE"

# Deployed / standalone, from src/backend (with LicensingMigrationDatabase__* set):
umask 077
dotnet run --project licensing/Sankrav.Retail.Admin.Api -- \
  bootstrap-admin prepare --verified-email "$VERIFIED_EMAIL" \
  --verification-reference "$ATTESTATION_REFERENCE" --admin-origin "$ADMIN_ORIGIN" \
  > "$PROTECTED_PROOF_FILE"
```
