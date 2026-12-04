using SugarBags.UI.Api;

namespace SugarBags.UI.Camera;

/// <summary>A photo with the bag's corners as the user accepted them.</summary>
/// <param name="PhotoUrl">Object URL of the whole photo, for showing it.</param>
/// <param name="CutOutUrl">Object URL of the flattened bag, as it stood in the photo.</param>
/// <param name="CompareUrl">
/// Object URL of the same with its long side horizontal, as the matching sees it; equal to
/// <paramref name="CutOutUrl"/> when the bag was photographed that way.
/// </param>
/// <remarks>Whoever receives it frees the URLs (<see cref="PhotoUrls.RevokeAsync"/>) when done.</remarks>
public sealed record CapturedBag(CapturedPhoto Photo, IReadOnlyList<double> Corners, string PhotoUrl, string CutOutUrl, string CompareUrl)
{
    /// <summary>The original photo with the corners, ready to send.</summary>
    public PhotoUpload ToUpload() => new(Photo.Content, Photo.ContentType, Corners);
}
