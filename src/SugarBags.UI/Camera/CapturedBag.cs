using SugarBags.UI.Api;

namespace SugarBags.UI.Camera;

/// <summary>A photo with the bag's corners as the user accepted them.</summary>
/// <param name="PhotoUrl">Object URL of the whole photo, for showing it.</param>
/// <param name="CutOutUrl">Object URL of the flattened bag, as the matching will see it.</param>
/// <remarks>Whoever receives it frees the two URLs (<see cref="PhotoUrls.RevokeAsync"/>) when done.</remarks>
public sealed record CapturedBag(CapturedPhoto Photo, IReadOnlyList<double> Corners, string PhotoUrl, string CutOutUrl)
{
    /// <summary>The original photo with the corners, ready to send.</summary>
    public PhotoUpload ToUpload() => new(Photo.Content, Photo.ContentType, Corners);
}
