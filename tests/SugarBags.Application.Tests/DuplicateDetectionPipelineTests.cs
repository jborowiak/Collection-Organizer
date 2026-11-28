using SugarBags.Application.DuplicateDetection;
using SugarBags.Application.Vision;
using SugarBags.Domain;

namespace SugarBags.Application.Tests;

public class DuplicateDetectionPipelineTests
{
    private static readonly Guid Same = new("11111111-0000-0000-0000-000000000000");
    private static readonly Guid Alike = new("22222222-0000-0000-0000-000000000000");
    private static readonly Guid NoPhoto = new("33333333-0000-0000-0000-000000000000");

    private readonly Fakes _fakes = new();

    private DuplicateDetectionPipeline Pipeline(DuplicateDetectionOptions? options = null) =>
        new(_fakes, _fakes, _fakes, _fakes, options ?? new DuplicateDetectionOptions());

    [Fact]
    public async Task VerificationReordersTheShortlist()
    {
        // The look-alike is a little closer as an image, but only the same bag has matching details.
        _fakes.Retrieved = [new(Alike, 0.95, 0), new(Same, 0.90, 0)];
        _fakes.Inliers = new() { [Same] = [3, 200], [Alike] = [5] };

        var result = await Pipeline().CheckAsync(new DuplicateCheckRequest([1]));

        Assert.Equal([Same, Alike], result.Candidates.Select(c => c.ItemId));
        Assert.Equal(200, result.Candidates[0].Signals.Inliers); // the best photo of the item counts
        Assert.Equal(ConfidenceTier.High, result.Candidates[0].Tier);
        Assert.Equal(2, result.Timings.VerifiedCandidates);
        Assert.NotNull(result.Query);
    }

    [Fact]
    public async Task ItemWithoutPhotoIsMatchedByNameOnly()
    {
        _fakes.Retrieved = [new(NoPhoto, null, 0.9)];

        var result = await Pipeline().CheckAsync(new DuplicateCheckRequest([1], "Cafe"));

        var candidate = Assert.Single(result.Candidates);
        Assert.Equal(MatchMode.NameOnly, candidate.Mode);
        Assert.Equal(0, result.Timings.VerifiedCandidates);
    }

    [Fact]
    public async Task CheckByNameOnlyDoesNotTouchAnyImage()
    {
        _fakes.Retrieved = [new(Same, null, 0.8)];

        var result = await Pipeline().CheckAsync(new DuplicateCheckRequest(null, "  Cafe  "));

        Assert.Null(result.Query);
        Assert.Equal(new CandidateQuery(null, "Cafe", 50, 20), _fakes.LastQuery);
        Assert.Equal(MatchMode.NameOnly, Assert.Single(result.Candidates).Mode);
        Assert.Equal(0, _fakes.ImagesProcessed);
    }

    [Fact]
    public async Task ShowsAtMostTheConfiguredNumberAndNoHiddenCandidates()
    {
        _fakes.Retrieved = [new(Same, 0.9, 0), new(Alike, 0.1, 0), new(NoPhoto, 0.99, 0)];
        _fakes.Inliers = new() { [Same] = [60], [Alike] = [0], [NoPhoto] = [50] };

        var result = await Pipeline(new DuplicateDetectionOptions { MaxResults = 1 })
            .CheckAsync(new DuplicateCheckRequest([1]));

        Assert.Equal(NoPhoto, Assert.Single(result.Candidates).ItemId);
        Assert.Equal(3, result.Shortlist.Count);
        Assert.Equal(ConfidenceTier.Hidden, result.Shortlist[^1].Tier);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task RequiresAPhotoOrAName(string? name) =>
        await Assert.ThrowsAsync<ArgumentException>(
            () => Pipeline().CheckAsync(new DuplicateCheckRequest([], name)));

    /// <summary>Features carry the item id and photo number, from which the inliers are looked up.</summary>
    private sealed class Fakes : IBagImagePreparer, IImageEmbedder, IGeometricVerifier, ICandidateRetriever
    {
        public IReadOnlyList<RetrievedCandidate> Retrieved { get; set; } = [];

        public Dictionary<Guid, int[]> Inliers { get; set; } = [];

        public CandidateQuery? LastQuery { get; private set; }

        public int ImagesProcessed { get; private set; }

        public string ModelVersion => "fake";

        public PreparedBag Prepare(byte[] file, IReadOnlyList<ImagePoint>? corners = null)
        {
            ImagesProcessed++;
            var image = new ImageData(1, 1, new byte[3]);
            return new PreparedBag(image, image, corners);
        }

        public float[] Embed(ImageData image) => [1];

        public ImageFeatures Extract(ImageData image) => new([], [], 1);

        public int CountInliers(ImageFeatures query, ImageFeatures candidate)
        {
            var item = new Guid(candidate.Descriptors[..16]);
            return Inliers[item][candidate.Descriptors[16]];
        }

        public Task<IReadOnlyList<RetrievedCandidate>> RetrieveAsync(
            CandidateQuery query, CancellationToken cancellationToken = default)
        {
            LastQuery = query;
            return Task.FromResult(Retrieved);
        }

        public Task<IReadOnlyList<ImageFeatures>> GetFeaturesAsync(Guid itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ImageFeatures>>(
                Inliers[itemId]
                    .Select((_, photo) => new ImageFeatures([0, 0], [.. itemId.ToByteArray(), (byte)photo], 17))
                    .ToList());
    }
}
