using OpenCvSharp;

namespace SugarBags.Vision;

/// <summary>Finds the four corners of the bag in a normalized photo.</summary>
public interface ICornerDetector
{
    CornerDetection Detect(Mat image);
}
