# Merchant sign-in during Licensing browser acceptance

Use disposable synthetic merchant accounts. Keep administrator sign-in and MFA real.
Run `python3 eng/bootstrap-packages.py` before the merchant integration test.

Build both shipping web applications, then exercise the authenticated delegation boundary from the repository root.

```sh
(cd src/frontend/sankrav-retail && bun run build)
(cd src/frontend/licensing && bun run build)
(cd src/backend && BILLING_DELEGATION_RUN_BROWSER=1 dotnet test --project tests/licensing/integration/Sankrav.Retail.Admin.Integration.Tests.csproj --filter-class '*BillingDelegationBrowserTests')
```

## Standalone Compose cases

Standalone Compose images have no test host. Supply `RETAIL_ACCOUNT_SESSIONS_FILE` as the absolute path of
a private JSON object mapping each lowercase test email to the `session` object from a successful local
Retail web completion. Run these cases only with disposable actors and the matching local database. A
session from another project or a database that was recreated will fail live validation.

For the stack browser case, sign in with a verified test account named `owner@licensing-stack.test`,
complete two-step verification and leave the account without a shop. The notice delivery case uses
`owner@notice-email-delivery.test` as payer. Supply the session after provisioning the target database and
before starting the acceptance phase. A runner that starts with an empty database needs that provisioning
step. Do not record traces or print tokens. Keep this file outside the repository, restrict it to the
current user and remove it after the run.
