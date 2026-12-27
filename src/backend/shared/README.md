# Shared Backend Libraries

Run `python3 eng/bootstrap-packages.py` from the repository root before restoring the merchant consumer.
Then run the following commands from `src/backend`.

## Build

```bash
dotnet build Sankrav.Retail.slnx                                    # all backends, shared, and tests
dotnet build sankrav-retail/Sankrav.Retail.slnx            # merchant backend + shared
dotnet build licensing/Sankrav.Retail.Admin.slnx   # licensing service + shared
```

## Test

Run both consumer suites with Docker available.

```bash
dotnet test --project tests/shared/SafeDiagnosticsConsumerRegressionTests/Sankrav.Retail.Shared.SafeDiagnosticsConsumerRegressionTests.csproj
dotnet test --project tests/shared/SharedSecurityConsumerRegressionTests/Sankrav.Retail.Shared.SharedSecurityConsumerRegressionTests.csproj
```

Set `INTEGRATION_TEST_PREGENERATED_HANDLERS=1` only for assemblies built with generated handlers.

## Rules for changing these libraries

- Every change affects both backends: build `src/backend/Sankrav.Retail.slnx`, run both consumer regression projects, and run touched merchant/licensing suites.
- `Contracts/V1` types define the wire format between independently deployed services — never break JSON property names, paths, shapes, or bounds for an existing `V1` contract.
- Never weaken redaction, safe-error mapping, or signed-assertion verification ([security invariants](architecture_doc/architecture.md#security-invariants)).
- If you add a new shared project, add it to all three `.slnx` files and to the `dotnet restore` `COPY` layers in `Dockerfile` and `Dockerfile.migrate` for both merchant and licensing.
