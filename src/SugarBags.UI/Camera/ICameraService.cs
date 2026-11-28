namespace SugarBags.UI.Camera;

/// <summary>A photo taken with the camera or picked from the device.</summary>
public sealed record CapturedPhoto(byte[] Content, string ContentType, string FileName);

/// <summary>
/// Taking or picking a photo (architecture §4.1). The browser implementation lives in the web
/// app; a native app (phase 2) brings its own.
/// </summary>
public interface ICameraService
{
    /// <summary>Opens the camera (in a desktop browser: the file picker).</summary>
    /// <returns>The photo, or null when the user cancelled.</returns>
    Task<CapturedPhoto?> TakePhotoAsync();

    /// <summary>Opens the device's photo or file picker.</summary>
    /// <returns>The photo, or null when the user cancelled.</returns>
    Task<CapturedPhoto?> ChoosePhotoAsync();
}
