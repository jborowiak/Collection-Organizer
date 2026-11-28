using System.Runtime.InteropServices;
using OpenCvSharp;
using OpenCvSharp.Features2D;
using SugarBags.Application.Vision;

namespace SugarBags.Vision;

/// <summary>
/// SIFT keypoints, nearest-neighbour matching with Lowe's ratio test and a RANSAC homography;
/// the result is the number of inliers (architecture §2.2 Stage 2). Thread-safe.
/// </summary>
public sealed class SiftVerifier : IGeometricVerifier
{
    public const int MaxKeypoints = 1000;

    private const double RatioTest = 0.75;
    private const double RansacReprojectionThreshold = 3.0;

    /// <summary>A homography needs four point pairs.</summary>
    private const int MinMatches = 4;

    public ImageFeatures Extract(ImageData image)
    {
        using var color = image.ToMat();
        using var gray = new Mat();
        Cv2.CvtColor(color, gray, ColorConversionCodes.BGR2GRAY);

        using var sift = SIFT.Create(MaxKeypoints);
        using var descriptors = new Mat();
        sift.DetectAndCompute(gray, null, out var keypoints, descriptors);

        // OpenCV may return a few more keypoints than asked for.
        var count = Math.Min(keypoints.Length, MaxKeypoints);
        var length = sift.DescriptorSize;
        var positions = new float[count * 2];
        var bytes = new byte[count * length];
        if (count > 0)
        {
            for (var i = 0; i < count; i++)
            {
                positions[2 * i] = keypoints[i].Pt.X;
                positions[(2 * i) + 1] = keypoints[i].Pt.Y;
            }

            // SIFT descriptors are whole numbers from 0 to 255, so bytes hold them without loss.
            using var compact = new Mat();
            descriptors.ConvertTo(compact, MatType.CV_8U);
            Marshal.Copy(compact.Data, bytes, 0, bytes.Length);
        }

        return new ImageFeatures(positions, bytes, length);
    }

    public int CountInliers(ImageFeatures query, ImageFeatures candidate)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(candidate);
        if (query.Count < MinMatches || candidate.Count < MinMatches)
        {
            return 0;
        }

        using var queryDescriptors = Descriptors(query);
        using var candidateDescriptors = Descriptors(candidate);
        using var matcher = new BFMatcher(NormTypes.L2);

        // Each candidate keypoint may be used once; otherwise many query keypoints could pile up
        // on one point and look consistent.
        var matches = matcher.KnnMatch(queryDescriptors, candidateDescriptors, 2)
            .Where(m => m.Length == 2 && m[0].Distance < RatioTest * m[1].Distance)
            .Select(m => m[0])
            .GroupBy(m => m.TrainIdx)
            .Select(g => g.MinBy(m => m.Distance))
            .ToList();
        if (matches.Count < MinMatches)
        {
            return 0;
        }

        var source = matches.Select(m => Position(query, m.QueryIdx)).ToList();
        var target = matches.Select(m => Position(candidate, m.TrainIdx)).ToList();
        using var inliers = new Mat();
        using var homography = Cv2.FindHomography(
            source, target, HomographyMethods.Ransac, RansacReprojectionThreshold, inliers);

        // A mirrored or collapsed mapping cannot come from photographing the same print.
        if (homography.Empty() || Determinant(homography) <= 0)
        {
            return 0;
        }

        return Cv2.CountNonZero(inliers);
    }

    private static Mat Descriptors(ImageFeatures features)
    {
        var mat = new Mat(features.Count, features.DescriptorLength, MatType.CV_8U);
        var bytes = features.Descriptors.ToArray();
        Marshal.Copy(bytes, 0, mat.Data, bytes.Length);
        return mat;
    }

    private static Point2d Position(ImageFeatures features, int index) =>
        new(features.Positions[2 * index], features.Positions[(2 * index) + 1]);

    /// <summary>The determinant of the linear part: negative for a mirror image.</summary>
    private static double Determinant(Mat homography) =>
        (homography.At<double>(0, 0) * homography.At<double>(1, 1))
        - (homography.At<double>(0, 1) * homography.At<double>(1, 0));
}
