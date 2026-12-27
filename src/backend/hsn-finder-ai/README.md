# Sankrav Retail GST Info Finder

Review the [provider and scaling constraints](architecture_doc/architecture.md).

## Build, run, test

Run from `src/backend` after configuring the provider.

```bash
dotnet build hsn-finder-ai/Sankrav.Retail.HsnFinder.sln
dotnet run --project hsn-finder-ai/Sankrav.Retail.HsnFinder.Api/HsnFinder.Api.csproj
dotnet test --solution hsn-finder-ai/Sankrav.Retail.HsnFinder.sln
```

## Configuration traps

For providers without Responses or hosted search, set `Ai:Api=ChatCompletions` and `Ai:WebSearch:Enabled=false`.
Check the GST provider key independently. A running model service does not prove GST connectivity.

The ignored `Sankrav.Retail.HsnFinder.Api/appsettings.secrets.json` and user secrets override environment
variables. Copy `appsettings.secrets.json.example`, or set the same keys with `dotnet user-secrets` on the API project.

## Local Docker stack

Set the `SANKRAV_RETAIL_HSN_*` and `SANKRAV_RETAIL_GST_LOOKUP_*` variables in private `src/docker/.env`.
From `src/docker`, run `docker compose --profile full up -d --build`.

## Cluster

Restart the service after changing vault secrets. See [Retail on the cluster](../../../deploy/k3s/README.md).
