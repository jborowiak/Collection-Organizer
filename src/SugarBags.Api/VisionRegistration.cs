using SugarBags.Application.Vision;
using SugarBags.Vision;

namespace SugarBags.Api;

public static class VisionRegistration
{
    private const string DefaultModelPath = "models/dinov2-small.onnx";

    /// <summary>The image processing of <c>SugarBags.Vision</c>; everything is a thread-safe singleton.</summary>
    /// <exception cref="InvalidOperationException">The model file is missing.</exception>
    public static IServiceCollection AddVision(
        this IServiceCollection services, IConfiguration configuration, string contentRoot)
    {
        // A relative path starts at the app's folder.
        var path = Path.GetFullPath(configuration["Vision:ModelPath"] ?? DefaultModelPath, contentRoot);

        // Checked now, so that a missing model stops the app instead of failing every photo.
        if (!File.Exists(path))
        {
            throw new InvalidOperationException(
                $"Embedding model not found at '{path}'. Run tools/get-model.ps1 or tools/get-model.sh, or set Vision:ModelPath.");
        }

        services.AddSingleton<IImageEmbedder>(_ => new Dinov2Embedder(path));
        services.AddSingleton<ICornerDetector, ColorCornerDetector>();
        services.AddSingleton<IBagImagePreparer>(p => new BagImagePreparer(p.GetRequiredService<ICornerDetector>()));
        services.AddSingleton<IGeometricVerifier, SiftVerifier>();
        services.AddSingleton<IPhotoImaging, PhotoImaging>();
        return services;
    }
}
