using Microsoft.Extensions.Caching.Memory;
using SugarBags.Application.Storage;
using SugarBags.Application.Vision;

namespace SugarBags.Infrastructure.DuplicateDetection;

/// <summary>
/// The stored keypoint files, kept in memory once loaded, up to a size limit. One instance per app;
/// indexing removes what it replaces, which is enough with the single replica of the MVP.
/// </summary>
public sealed class KeypointCache(IPhotoStorage storage) : IDisposable
{
    /// <summary>About 2,000 photos at 120 KB each.</summary>
    public const long MaxBytes = 256L * 1024 * 1024;

    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = MaxBytes });

    /// <returns>Null when the file does not exist.</returns>
    /// <exception cref="InvalidDataException">The file is damaged.</exception>
    public async Task<ImageFeatures?> GetAsync(string name, CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(name, out ImageFeatures? cached))
        {
            return cached;
        }

        byte[] file;
        try
        {
            file = await storage.DownloadAsync(PhotoContainer.Keypoints, name, cancellationToken);
        }
        catch (FileNotFoundException)
        {
            return null;
        }

        var features = ImageFeatures.Deserialize(file);
        _cache.Set(name, features, new MemoryCacheEntryOptions { Size = file.Length });
        return features;
    }

    public void Remove(string name) => _cache.Remove(name);

    public void Dispose() => _cache.Dispose();
}
