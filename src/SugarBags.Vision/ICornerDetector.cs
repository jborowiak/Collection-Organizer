using OpenCvSharp;

namespace SugarBags.Vision;

/// <param name="Corners">The detected corners, or the full image when nothing was found.</param>
/// <param name="Confidence">0..1; 0 means that no bag was found.</param>
public sealed record CornerDetection(Quadrilateral Corners, double Confidence)
{
    public bool Found => Confidence > 0;
}

/// <summary>Finds the four corners of the bag in a normalized photo.</summary>
public interface ICornerDetector
{
    CornerDetection Detect(Mat image);
}
