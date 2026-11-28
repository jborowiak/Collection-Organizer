namespace SugarBags.Application.Vision;

/// <summary>The uploaded file cannot be read as an image, or the corners given for it cannot be used.</summary>
public sealed class UnusablePhotoException(string message, Exception? innerException = null)
    : Exception(message, innerException);
