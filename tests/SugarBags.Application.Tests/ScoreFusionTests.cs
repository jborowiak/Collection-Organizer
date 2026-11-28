using SugarBags.Application.DuplicateDetection;
using SugarBags.Domain;

namespace SugarBags.Application.Tests;

public class ScoreFusionTests
{
    /// <summary>Fixed values, so that calibrating the defaults does not change these tests.</summary>
    private static readonly DuplicateDetectionOptions Options = new()
    {
        VisualWeight = 0.45,
        GeometricWeight = 0.45,
        TextWeight = 0.10,
        VisualFloor = 0,
        VisualCeiling = 1,
        GeometricSaturationInliers = 50,
        ConfirmingInliers = 10,
        HighInliers = 40,
        HighScore = 0.80,
        MediumScore = 0.60,
        LowScore = 0.45,
        NameOnlyMinScore = 0.35,
    };

    private readonly ScoreFusion _fusion = new(Options);

    private static CandidateSignals Visual(double similarity, int inliers, double text = 0, int id = 1) =>
        new(Id(id), similarity, inliers, text);

    private static CandidateSignals Name(double text, int id = 2) => new(Id(id), null, null, text);

    private static Guid Id(int value) => new(value, 0, 0, new byte[8]);

    [Fact]
    public void VisualScoreFollowsTheFormula()
    {
        var result = _fusion.Score(Visual(similarity: 0.8, inliers: 25, text: 0.5));

        Assert.Equal(MatchMode.Visual, result.Mode);
        Assert.Equal((0.45 * 0.8) + (0.45 * 0.5) + (0.10 * 0.5), result.Score, 10);
    }

    [Fact]
    public void GeometricAndVisualSignalsStayBetweenZeroAndOne()
    {
        Assert.Equal(0.90, _fusion.Score(Visual(similarity: 1.2, inliers: 500)).Score, 10);
        Assert.Equal(0.0, _fusion.Score(Visual(similarity: -0.3, inliers: 0)).Score, 10);
    }

    [Fact]
    public void VisualSimilarityIsRescaledBetweenFloorAndCeiling()
    {
        var fusion = new ScoreFusion(new DuplicateDetectionOptions { VisualFloor = 0.5, VisualCeiling = 1.0 });

        Assert.Equal(0.45 * 0.5, fusion.Score(Visual(similarity: 0.75, inliers: 0)).Score, 10);
    }

    [Theory]
    [InlineData(0.50, 40, ConfidenceTier.High)] // enough inliers, whatever the score
    [InlineData(0.90, 39, ConfidenceTier.Medium)] // 0.405 + 0.351 = 0.756
    [InlineData(1.00, 39, ConfidenceTier.High)] // 0.45 + 0.351 = 0.801
    [InlineData(0.80, 27, ConfidenceTier.Medium)] // 0.603
    [InlineData(0.80, 26, ConfidenceTier.Low)] // 0.594
    [InlineData(0.80, 10, ConfidenceTier.Low)] // 0.450
    [InlineData(0.80, 9, ConfidenceTier.Hidden)] // 0.441
    public void VisualTiers(double similarity, int inliers, ConfidenceTier expected) =>
        Assert.Equal(expected, _fusion.Score(Visual(similarity, inliers)).Tier);

    [Theory]
    [InlineData(1.00, ConfidenceTier.Medium)]
    [InlineData(0.60, ConfidenceTier.Medium)]
    [InlineData(0.59, ConfidenceTier.Low)]
    [InlineData(0.35, ConfidenceTier.Low)]
    [InlineData(0.34, ConfidenceTier.Hidden)]
    public void NameOnlyTiersAreCappedAtSimilar(double text, ConfidenceTier expected)
    {
        var result = _fusion.Score(Name(text));

        Assert.Equal(MatchMode.NameOnly, result.Mode);
        Assert.Equal(text, result.Score, 10);
        Assert.Equal(expected, result.Tier);
    }

    [Fact]
    public void ConfirmedVisualMatchRanksAboveNameOnlyMatchWithTheSameScore()
    {
        // 0.45 * 0.8 + 0.45 * 0.5 = 0.585
        var visual = Visual(similarity: 0.8, inliers: 25, id: 9);
        var name = Name(0.585, id: 1);

        var ranked = _fusion.Rank([name, visual]);

        Assert.Equal([visual.ItemId, name.ItemId], ranked.Select(c => c.ItemId));
        Assert.Equal(ranked[0].Score, ranked[1].Score, 6);
    }

    [Fact]
    public void HigherScoreRanksFirstWhateverTheMode()
    {
        var weakVisual = Visual(similarity: 0.8, inliers: 25, id: 1);
        var strongName = Name(0.9, id: 2);

        Assert.Equal(strongName.ItemId, _fusion.Rank([weakVisual, strongName])[0].ItemId);
    }

    [Fact]
    public void RankingKeepsHiddenCandidates() =>
        Assert.Equal(ConfidenceTier.Hidden, Assert.Single(_fusion.Rank([Visual(0.1, 0)])).Tier);

    [Fact]
    public void RejectsAnEmptyVisualScale() =>
        Assert.Throws<ArgumentException>(() =>
            new ScoreFusion(new DuplicateDetectionOptions { VisualFloor = 1, VisualCeiling = 1 }));
}
