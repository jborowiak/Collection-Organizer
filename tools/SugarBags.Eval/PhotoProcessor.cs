using OpenCvSharp;
using SugarBags.Application.Vision;
using SugarBags.Vision;

namespace SugarBags.Eval;

/// <param name="Embeddings">One per rotation variant; a single one for queries.</param>
/// <param name="CornersFound">Null when cropping is switched off.</param>
internal sealed record ProcessedPhoto(
    Photo Photo,
    IReadOnlyList<float[]> Embeddings,
    bool? CornersFound,
    string OriginalThumbnail,
    string CropThumbnail);

/// <summary>Normalize, detect corners, warp and embed: the same steps for every photo.</summary>
internal sealed class PhotoProcessor(IImageEmbedder embedder, ICornerDetector? detector, MarkedCorners marked)
{
    private const int ThumbnailSide = 220;

    private readonly ImageNormalizer _normalizer = new();
    private readonly PerspectiveWarper _warper = new();

    /// <summary>Gallery photos are embedded in all rotation variants.</summary>
    public ProcessedPhoto Index(Photo photo) => Process(photo, allRotations: true, out _);

    /// <summary>Queries are embedded as photographed.</summary>
    /// <param name="elapsed">Time from reading the file to having the embedding.</param>
    public ProcessedPhoto Query(Photo photo, out TimeSpan elapsed) => Process(photo, allRotations: false, out elapsed);

    private ProcessedPhoto Process(Photo photo, bool allRotations, out TimeSpan elapsed)
    {
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        using var normalized = _normalizer.Normalize(File.ReadAllBytes(photo.Path));
        var detection = marked.Find(photo, normalized.Width, normalized.Height) is { } corners
            ? new CornerDetection(corners, 1)
            : detector?.Detect(normalized);
        using var bag = detection is { Found: true }
            ? _warper.Warp(normalized, detection.Corners)
            : normalized.Clone();

        var embeddings = new List<float[]>();
        if (allRotations)
        {
            foreach (var variant in RotationVariants.Create(bag))
            {
                using (variant)
                {
                    embeddings.Add(embedder.Embed(variant.Image.ToImageData()));
                }
            }
        }
        else
        {
            embeddings.Add(embedder.Embed(bag.ToImageData()));
        }

        elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(start);

        // Thumbnails are only for the report and are not part of the measured time.
        if (detection is { Found: true })
        {
            var outline = detection.Corners.Corners.Select(p => new Point((int)p.X, (int)p.Y));
            Cv2.Polylines(normalized, [outline], true, new Scalar(0, 255, 0), 5);
        }

        return new ProcessedPhoto(photo, embeddings, detection?.Found, Thumbnail(normalized), Thumbnail(bag));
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
