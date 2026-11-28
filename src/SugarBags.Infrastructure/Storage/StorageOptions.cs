using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace SugarBags.Infrastructure.Storage;

/// <summary>
/// How to reach the storage account: either a connection string (Azurite, locally) or the two
/// service addresses, used with the app's managed identity (Azure).
/// </summary>
public sealed class StorageOptions
{
    public const string Section = "Storage";

    /// <summary>Read from <c>ConnectionStrings:Storage</c>.</summary>
    public string? ConnectionString { get; set; }

    public Uri? BlobServiceUri { get; set; }

    public Uri? QueueServiceUri { get; set; }

    /// <summary>How long a read address for a photo works.</summary>
    public TimeSpan ReadUrlLifetime { get; set; } = TimeSpan.FromMinutes(15);

    public bool UsesConnectionString => !string.IsNullOrWhiteSpace(ConnectionString);

    public static StorageOptions Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(Section);
        var options = new StorageOptions { ConnectionString = configuration.GetConnectionString("Storage") };
        if (section[nameof(BlobServiceUri)] is { Length: > 0 } blobs)
        {
            options.BlobServiceUri = new Uri(blobs, UriKind.Absolute);
        }

        if (section[nameof(QueueServiceUri)] is { Length: > 0 } queues)
        {
            options.QueueServiceUri = new Uri(queues, UriKind.Absolute);
        }

        if (section[nameof(ReadUrlLifetime)] is { Length: > 0 } lifetime)
        {
            options.ReadUrlLifetime = TimeSpan.Parse(lifetime, CultureInfo.InvariantCulture);
        }

        return options;
    }

    public void Validate()
    {
        if (!UsesConnectionString && (BlobServiceUri is null || QueueServiceUri is null))
        {
            throw new InvalidOperationException(
                "Storage is not configured: set ConnectionStrings:Storage, or Storage:BlobServiceUri and Storage:QueueServiceUri.");
        }

        if (ReadUrlLifetime <= TimeSpan.Zero || ReadUrlLifetime > TimeSpan.FromDays(1))
        {
            throw new InvalidOperationException("Storage:ReadUrlLifetime must be between zero and one day.");
        }
    }
}
