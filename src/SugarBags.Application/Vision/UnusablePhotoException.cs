namespace SugarBags.Application.Vision;

/// <summary>The uploaded file cannot be read as an image, or the corners given for it cannot be used.</summary>
public sealed class UnusablePhotoException(UserMessage reason, Exception? innerException = null)
    : Exception(reason.Text, innerException)
{
    /// <summary>What to tell the user.</summary>
    public UserMessage Reason { get; } = reason;
}
