using SugarBags.Application.Vision;

namespace SugarBags.Application.Tests;

public class ImageFeaturesTests
{
    private static ImageFeatures Sample() => new([1.5f, 2f, 300.25f, 4f], [1, 2, 3, 250, 251, 252], 3);

    [Fact]
    public void SurvivesSerialization()
    {
        var original = Sample();

        var restored = ImageFeatures.Deserialize(original.Serialize());

        Assert.Equal(2, restored.Count);
        Assert.Equal(3, restored.DescriptorLength);
        Assert.Equal(original.Positions.ToArray(), restored.Positions.ToArray());
        Assert.Equal(original.Descriptors.ToArray(), restored.Descriptors.ToArray());
    }

    [Fact]
    public void CanBeEmpty() =>
        Assert.Equal(0, ImageFeatures.Deserialize(new ImageFeatures([], [], 128).Serialize()).Count);

    [Fact]
    public void RejectsTruncatedAndForeignData()
    {
        var file = Sample().Serialize();

        Assert.Throws<InvalidDataException>(() => ImageFeatures.Deserialize(file.AsSpan(0, file.Length - 1)));
        Assert.Throws<InvalidDataException>(() => ImageFeatures.Deserialize(new byte[40]));
        Assert.Throws<InvalidDataException>(() => ImageFeatures.Deserialize([]));
    }

    [Fact]
    public void RequiresOneDescriptorPerKeypoint() =>
        Assert.Throws<ArgumentException>(() => new ImageFeatures([1, 2], [1, 2], 3));
}
