# Barcode Master API

Keep the service and test build settings synchronized and independent of shared package management.
Review [lookup limitations](architecture_doc/architecture.md) before importing a batch.

## Configuration

Supply the PostgreSQL connection, JWT secret, issuer, audience and API key through private development settings,
user secrets or environment variables. Set `ASPNETCORE_URLS` explicitly because launch profiles are local.

## Build, run, test

Run from `src/backend` with Docker available for PostgreSQL tests.

```bash
dotnet build barcode-master-api/BarcodeAPI.sln
dotnet run --project barcode-master-api/BarcodeAPI.Api
dotnet test --solution barcode-master-api/BarcodeAPI.sln
dotnet test --project tests/barcode-master-api/BarcodeAPI.Api.Tests/BarcodeAPI.Api.Tests.csproj
```

Apply migrations separately before starting the service.

```bash
dotnet ef database update \
  --project barcode-master-api/BarcodeAPI.Infrastructure \
  --startup-project barcode-master-api/BarcodeAPI.Api
```
