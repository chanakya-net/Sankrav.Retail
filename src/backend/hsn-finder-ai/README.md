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
variables. Start from `appsettings.secrets.json.example` or configure the keys locally.

```bash
dotnet user-secrets set "Ai:ApiKey" "<provider key>" --project hsn-finder-ai/Sankrav.Retail.HsnFinder.Api
dotnet user-secrets set "Ai:Model" "<model>" --project hsn-finder-ai/Sankrav.Retail.HsnFinder.Api
dotnet user-secrets set "ApiKey:Key" "<shared service key>" --project hsn-finder-ai/Sankrav.Retail.HsnFinder.Api
dotnet user-secrets set "GstLookup:IndiaCos:ApiKey" "<IndiaCos key>" --project hsn-finder-ai/Sankrav.Retail.HsnFinder.Api
```

## Local Docker stack

Set the `SANKRAV_RETAIL_HSN_*` and `SANKRAV_RETAIL_GST_LOOKUP_*` variables in private `src/docker/.env`.
From `src/docker`, run `docker compose --profile full up -d --build`.

## Cluster

Restart the service after changing vault secrets. See [Retail on the cluster](../../../deploy/k3s/README.md).
