# Sankrav Retail GST Info Finder

Stateless ASP.NET Core service that suggests HSN codes and GST rates using an OpenAI-compatible model and looks up GST registrations by GSTIN through a configurable upstream provider (`IndiaCos` or `GstinApi`). Deployment identifiers retain their historical names (`hsn-finder` in Docker Compose, `intelibill-dev-hsn-finder` in Azure, and `HsnService` in merchant API settings).

It shares no code with the other backends. Target framework and package versions are pinned in its `.csproj` files (SDK in `src/backend/global.json`), and local `Directory.Build.props` / `Directory.Packages.props` disable the shared build settings and Central Package Management — never add its packages to the root `Directory.Packages.props`.

Contracts, security rules, and operational traps: [architecture_doc/architecture.md](architecture_doc/architecture.md).

## Build, run, test

Run `dotnet` from `src/backend`, where `global.json` pins the SDK and the test runner:

```bash
dotnet build hsn-finder-ai/Sankrav.Retail.HsnFinder.sln
dotnet run --project hsn-finder-ai/Sankrav.Retail.HsnFinder.Api/HsnFinder.Api.csproj   # http://localhost:5000
dotnet test --solution hsn-finder-ai/Sankrav.Retail.HsnFinder.sln
```

The API reference is served at `/scalar/v1` without authentication.

## Configuration traps

Option defaults live in `Sankrav.Retail.HsnFinder.Api/appsettings.json` and the bound `*Options` classes:

- **Fail-closed startup**: the host refuses to start without `Ai:ApiKey` or `Ai:Model`, with an `Ai:Endpoint` that is not an absolute `http(s)` URL, or with an invalid `Ai:ReasoningEffort` (set `Ai:Api=ChatCompletions` and `Ai:WebSearch:Enabled=false` for providers without the OpenAI Responses API or hosted web search). If the selected `GstLookup:Provider` lacks its API key, GST lookups return `503` while the host stays up.
- **Local secret precedence trap**: gitignored `Sankrav.Retail.HsnFinder.Api/appsettings.secrets.json` (copy from `appsettings.secrets.json.example`) and `dotnet user-secrets` are loaded **after** environment variables and override them:

  ```bash
  dotnet user-secrets set "Ai:ApiKey" "<provider key>" --project hsn-finder-ai/Sankrav.Retail.HsnFinder.Api
  dotnet user-secrets set "Ai:Model" "<model>" --project hsn-finder-ai/Sankrav.Retail.HsnFinder.Api
  dotnet user-secrets set "ApiKey:Key" "<shared service key>" --project hsn-finder-ai/Sankrav.Retail.HsnFinder.Api
  dotnet user-secrets set "GstLookup:IndiaCos:ApiKey" "<IndiaCos key>" --project hsn-finder-ai/Sankrav.Retail.HsnFinder.Api
  ```

## Local Docker stack

`docker compose --profile full up -d --build` in `src/docker` runs `hsn-finder` on `http://127.0.0.1:5279` and wires the merchant API to it using `SANKRAV_RETAIL_HSN_*` and `SANKRAV_RETAIL_GST_LOOKUP_*` from the gitignored `src/docker/.env` (see `src/docker/docker-compose.yml`).

## Azure Dev

Released with the merchant stack before the merchant API as the internal Container App `intelibill-dev-hsn-finder`. Secret names and initial provisioning (`enable_hsn_finder_secrets = false` before Key Vault secrets exist; secret rotations require an app restart) are documented in the [Dev runbook](../../../.tofu/README.md).
