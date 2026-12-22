# Shared Backend Libraries

Three non-deployable class libraries compiled into both the [merchant API](../sankrav-retail/architecture_doc/architecture.md) and the [licensing service](../licensing/architecture_doc/architecture.md): versioned wire contracts (`Sankrav.Retail.Shared.Contracts`), credential and signed-assertion primitives (`Sankrav.Retail.Shared.Security`), and host infrastructure for safe errors, redacted logging/tracing, PostgreSQL persistence, leased HTTP outbox delivery, and Wolverine registration (`Sankrav.Retail.Shared.Web`).

Design, persistence primitives, and security invariants: [architecture_doc/architecture.md](architecture_doc/architecture.md).

## Build

Run `dotnet` from `src/backend`, where `global.json` pins the SDK and the test runner:

```bash
dotnet build Sankrav.Retail.slnx                                    # all backends, shared, and tests
dotnet build sankrav-retail/Sankrav.Retail.slnx            # merchant backend + shared
dotnet build licensing/Sankrav.Retail.Admin.slnx   # licensing service + shared
```

## Test

Shared libraries are verified through two consumer regression suites (listed in `src/backend/Sankrav.Retail.slnx` only; Docker required for Testcontainers PostgreSQL and real merchant/licensing hosts):

```bash
dotnet test --project tests/shared/SafeDiagnosticsConsumerRegressionTests/Sankrav.Retail.Shared.SafeDiagnosticsConsumerRegressionTests.csproj
dotnet test --project tests/shared/SharedSecurityConsumerRegressionTests/Sankrav.Retail.Shared.SharedSecurityConsumerRegressionTests.csproj
```

`Sankrav.Retail.Api.Unit.Tests` (`Logging/` and `Middleware/ExceptionHandlingMiddlewareTests.cs`) also covers `Shared.Web` unit behavior.

Consumer test factories compile Wolverine handlers at run time on cold builds; set `INTEGRATION_TEST_PREGENERATED_HANDLERS=1` only when API assemblies were built with pre-generated handlers (production hosts still refuse missing generated handlers outside `Development`).

## Rules for changing these libraries

- Every change affects both backends: build `src/backend/Sankrav.Retail.slnx`, run both consumer regression projects, and run touched merchant/licensing suites.
- `Contracts/V1` types define the wire format between independently deployed services — never break JSON property names, paths, shapes, or bounds for an existing `V1` contract.
- Never weaken redaction, safe-error mapping, or signed-assertion verification ([security invariants](architecture_doc/architecture.md#security-invariants)).
- If you add a new shared project, add it to all three `.slnx` files and to the `dotnet restore` `COPY` layers in `Dockerfile` and `Dockerfile.migrate` for both merchant and licensing.
