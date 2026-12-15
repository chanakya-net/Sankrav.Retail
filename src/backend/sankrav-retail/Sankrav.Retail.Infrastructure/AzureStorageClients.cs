using Azure.Data.Tables;
using Azure.Storage.Blobs;

namespace Sankrav.Retail.Infrastructure;

/// <summary>
/// Builds Azure Storage clients from a connection string (local emulator) or, failing that,
/// a service URI reached with the shared Azure credential.
/// </summary>
internal static class AzureStorageClients
{
    public static BlobContainerClient CreateBlobContainerClient(
        string? connectionString,
        string? blobServiceUri,
        string? managedIdentityClientId,
        string containerName,
        string missingServiceUriMessage)
    {
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            var emulatorClient = new BlobServiceClient(connectionString);
            return emulatorClient.GetBlobContainerClient(containerName);
        }

        if (string.IsNullOrWhiteSpace(blobServiceUri))
        {
            throw new InvalidOperationException(missingServiceUriMessage);
        }

        var credential = AzureCredentials.Create(managedIdentityClientId);
        var serviceClient = new BlobServiceClient(new Uri(blobServiceUri), credential);
        return serviceClient.GetBlobContainerClient(containerName);
    }

    public static TableServiceClient CreateTableServiceClient(
        string? connectionString,
        string? tableServiceUri,
        string? managedIdentityClientId,
        string missingServiceUriMessage)
    {
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            return new TableServiceClient(connectionString);
        }

        if (string.IsNullOrWhiteSpace(tableServiceUri))
        {
            throw new InvalidOperationException(missingServiceUriMessage);
        }

        var credential = AzureCredentials.Create(managedIdentityClientId);
        return new TableServiceClient(new Uri(tableServiceUri), credential);
    }
}
