using OpenCvSharp;
using SugarBags.Application.Vision;
using SugarBags.Vision;

namespace SugarBags.Eval;

/// <param name="CornersFound">Null when cropping is switched off.</param>
internal sealed record ProcessedPhoto(Photo Photo, bool? CornersFound, string OriginalThumbnail, string CropThumbnail);

/// <param name="Embeddings">One per rotation variant.</param>
internal sealed record GalleryBag(Guid ItemId, ProcessedPhoto Picture, IReadOnlyList<float[]> Embeddings, ImageFeatures Features);

/// <summary>Indexes gallery photos and makes the pictures for the report.</summary>
internal sealed class PhotoProcessor(
    IBagImagePreparer preparer, IImageEmbedder embedder, IGeometricVerifier verifier, bool cropping)
{
    private const int ThumbnailSide = 220;

    /// <summary>The same work the indexing pipeline will do: all rotation variants and the features.</summary>
    public GalleryBag Index(Guid itemId, Photo photo, IReadOnlyList<ImagePoint>? corners)
    {
        var prepared = preparer.Prepare(File.ReadAllBytes(photo.Path), corners);
        using var bag = prepared.Bag.ToMat();

        var embeddings = new List<float[]>();
        foreach (var variant in RotationVariants.Create(bag))
        {
            using (variant)
            {
                embeddings.Add(embedder.Embed(variant.Image.ToImageData()));
            }
        }

        return new GalleryBag(itemId, Describe(photo, prepared), embeddings, verifier.Extract(prepared.Bag));
    }

    public ProcessedPhoto Describe(Photo photo, PreparedBag prepared)
    {
        using var normalized = prepared.Normalized.ToMat();
        using var bag = prepared.Bag.ToMat();
        if (prepared.Corners is { } corners)
        {
            var outline = corners.Select(p => new Point((int)(p.X * (normalized.Width - 1)), (int)(p.Y * (normalized.Height - 1))));
            Cv2.Polylines(normalized, [outline], true, new Scalar(0, 255, 0), 5);
        }

        return new ProcessedPhoto(
            photo, cropping ? prepared.Corners is not null : null, Thumbnail(normalized), Thumbnail(bag));
    }

    /// <summary>A small JPEG as a data URI, so that the report is a single file.</summary>
    private static string Thumbnail(Mat image)
    {
        var scale = Math.Min(1.0, (double)ThumbnailSide / Math.Max(image.Width, image.Height));
        using var small = new Mat();
        Cv2.Resize(image, small, new Size(), scale, scale, InterpolationFlags.Area);
        Cv2.ImEncode(".jpg", small, out var bytes, new ImageEncodingParam(ImwriteFlags.JpegQuality, 80));
        return "data:image/jpeg;base64," + Convert.ToBase64String(bytes);
    }
}
