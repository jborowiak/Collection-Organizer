namespace SugarBags.Vision.Tests;

public class RotationVariantsTests
{
    [Theory]
    [InlineData(400, 100, new[] { 0, 180 })]
    [InlineData(100, 400, new[] { 0, 180 })]
    [InlineData(120, 100, new[] { 0, 180 })]
    [InlineData(115, 100, new[] { 0, 180, 90, 270 })]
    [InlineData(100, 100, new[] { 0, 180, 90, 270 })]
    public void AddsQuarterTurnsOnlyForRoughlySquareBags(int width, int height, int[] expected)
    {
        using var bag = TestImages.Bag(width, height);

        var variants = RotationVariants.Create(bag);

        Assert.Equal(expected, variants.Select(v => v.Degrees));
        foreach (var variant in variants)
        {
            variant.Dispose();
        }
    }
}
