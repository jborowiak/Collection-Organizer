using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using SugarBags.Application.Storage;

namespace SugarBags.Infrastructure.Storage;

/// <summary>
/// Photo files in Azure Blob Storage. Read addresses are signed with the account key when a
/// connection string is used, and with a user delegation key under a managed identity.
/// </summary>
public sealed class BlobPhotoStorage(BlobServiceClient service, StorageOptions options, TimeProvider time)
    : IPhotoStorage, IDisposable
{
    /// <summary>Allowance for clocks that disagree.</summary>
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan DelegationKeyLifetime = TimeSpan.FromHours(2);

    private readonly SemaphoreSlim _keyLock = new(1, 1);
    private UserDelegationKey? _key;

    public static string ContainerName(PhotoContainer container) => container.ToString().ToLowerInvariant();

    public async Task EnsureCreatedAsync(CancellationToken cancellationToken = default)
    {
        foreach (var container in Enum.GetValues<PhotoContainer>())
        {
            // Containers are private: nothing can be read without a signed address.
            await service.GetBlobContainerClient(ContainerName(container))
                .CreateIfNotExistsAsync(cancellationToken: cancellationToken);
        }
    }

    public async Task UploadAsync(
        PhotoContainer container, string name, Stream content, string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        await Blob(container, name).UploadAsync(
            content,
            new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = contentType } },
            cancellationToken);
    }

    public async Task<byte[]> DownloadAsync(
        PhotoContainer container, string name, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await Blob(container, name).DownloadContentAsync(cancellationToken);
            return result.Value.Content.ToArray();
        }
        catch (RequestFailedException exception) when (exception.ErrorCode == BlobErrorCode.BlobNotFound)
        {
            throw new FileNotFoundException($"There is no file '{name}' in {ContainerName(container)}.", name, exception);
        }
    }

    public async Task<bool> DeleteAsync(
        PhotoContainer container, string name, CancellationToken cancellationToken = default) =>
        await Blob(container, name).DeleteIfExistsAsync(cancellationToken: cancellationToken);

    public async Task<Uri> GetReadUrlAsync(
        PhotoContainer container, string name, CancellationToken cancellationToken = default)
    {
        var blob = Blob(container, name);
        var now = time.GetUtcNow();
        var expires = now + options.ReadUrlLifetime;
        var sas = new BlobSasBuilder(BlobSasPermissions.Read, expires)
        {
            BlobContainerName = blob.BlobContainerName,
            BlobName = blob.Name,
            Resource = "b",
            StartsOn = now - ClockSkew,
        };

        if (blob.CanGenerateSasUri)
        {
            return blob.GenerateSasUri(sas);
        }

        sas.Protocol = SasProtocol.Https;
        var key = await DelegationKeyAsync(expires, cancellationToken);
        return new BlobUriBuilder(blob.Uri) { Sas = sas.ToSasQueryParameters(key, service.AccountName) }.ToUri();
    }

    public void Dispose() => _keyLock.Dispose();

    private BlobClient Blob(PhotoContainer container, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return service.GetBlobContainerClient(ContainerName(container)).GetBlobClient(name);
    }

    /// <summary>A cached user delegation key that outlives an address expiring at the given time.</summary>
    private async Task<UserDelegationKey> DelegationKeyAsync(DateTimeOffset validUntil, CancellationToken cancellationToken)
    {
        await _keyLock.WaitAsync(cancellationToken);
        try
        {
            if (_key is null || _key.SignedExpiresOn < validUntil)
            {
                var now = time.GetUtcNow();
                _key = await service.GetUserDelegationKeyAsync(
                    now - ClockSkew, now + options.ReadUrlLifetime + DelegationKeyLifetime, cancellationToken);
            }

            return _key;
        }
        finally
        {
            _keyLock.Release();
        }
    }
}
