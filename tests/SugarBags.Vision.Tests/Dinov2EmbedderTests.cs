using OpenCvSharp;
using SugarBags.Domain;

namespace SugarBags.Vision.Tests;

/// <summary>Needs the model file: run tools/get-model.ps1 or tools/get-model.sh first.</summary>
public sealed class Dinov2EmbedderTests(Dinov2EmbedderTests.ModelFixture fixture)
    : IClassFixture<Dinov2EmbedderTests.ModelFixture>
{
    private readonly Dinov2Embedder _embedder = fixture.Embedder;

    [Fact]
    public void ReturnsAUnitVectorOfTheModelDimension()
    {
        using var bag = TestImages.Bag();

        var embedding = _embedder.Embed(bag.ToImageData());

        Assert.Equal(384, EmbeddingModel.Dimensions);
        Assert.Equal(EmbeddingModel.Dimensions, embedding.Length);
        Assert.Equal(1.0, Math.Sqrt(TestImages.Cosine(embedding, embedding)), 5);
    }

    [Fact]
    public void IdenticalImagesHaveCosineOne()
    {
        using var first = TestImages.Bag();
        using var second = first.Clone();

        var similarity = TestImages.Cosine(
            _embedder.Embed(first.ToImageData()),
            _embedder.Embed(second.ToImageData()));

        Assert.Equal(1.0, similarity, 4);
    }

    [Fact]
    public void ARotatedCopyMatchesThroughTheRotationVariants()
    {
        using var bag = TestImages.Bag();
        using var upsideDown = new Mat();
        Cv2.Rotate(bag, upsideDown, RotateFlags.Rotate180);
        var query = _embedder.Embed(upsideDown.ToImageData());

        var scores = new Dictionary<int, double>();
        foreach (var variant in RotationVariants.Create(bag))
        {
            using (variant)
            {
                scores[variant.Degrees] = TestImages.Cosine(query, _embedder.Embed(variant.Image.ToImageData()));
            }
        }

        Assert.Equal(1.0, scores[180], 3);
        Assert.True(scores[0] < 0.99, $"The unrotated image should match worse, got {scores[0]}.");
    }

    [Fact]
    public async Task GivesTheSameResultsFromSeveralThreads()
    {
        using var bag = TestImages.Bag();
        var image = bag.ToImageData();
        var expected = _embedder.Embed(image);

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => _embedder.Embed(image))));

        Assert.All(results, result => Assert.Equal(1.0, TestImages.Cosine(expected, result), 4));
    }

    [Fact]
    public void ConvertsSubImagesCorrectly()
    {
        using var bag = TestImages.Bag();
        using var view = new Mat(bag, new Rect(10, 10, 100, 60));

        using var roundTrip = view.ToImageData().ToMat();

        Assert.Equal(0, Cv2.Norm(view, roundTrip, NormTypes.INF));
    }

    public sealed class ModelFixture : IDisposable
    {
        public Dinov2Embedder Embedder { get; } = new(FindModel());

        public void Dispose() => Embedder.Dispose();

        private static string FindModel()
        {
            for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            {
                if (File.Exists(Path.Combine(folder.FullName, "SugarBags.slnx")))
                {
                    return Path.Combine(folder.FullName, "models", "dinov2-small.onnx");
                }
            }

            throw new InvalidOperationException("Repository root not found.");
        }
    }
}
