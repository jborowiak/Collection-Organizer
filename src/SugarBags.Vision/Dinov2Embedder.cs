using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;
using SugarBags.Application.Vision;
using SugarBags.Domain;

namespace SugarBags.Vision;

/// <summary>
/// DINOv2 ViT-S/14 through ONNX Runtime (see <c>models/README.md</c>). The model is loaded once,
/// on first use; register this class as a singleton. <see cref="Embed"/> is thread-safe.
/// </summary>
public sealed class Dinov2Embedder : IImageEmbedder, IDisposable
{
    private const int InputSide = 224;
    private const string InputName = "pixel_values";
    private const string OutputName = "last_hidden_state";

    // ImageNet statistics in R, G, B order.
    private static readonly float[] Mean = [0.485f, 0.456f, 0.406f];
    private static readonly float[] Std = [0.229f, 0.224f, 0.225f];

    private readonly Lazy<InferenceSession> _session;

    public Dinov2Embedder(string modelPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelPath);
        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException(
                "Embedding model not found. Run tools/get-model.ps1 or tools/get-model.sh.", modelPath);
        }

        _session = new Lazy<InferenceSession>(() => new InferenceSession(modelPath));
    }

    public string ModelVersion => EmbeddingModel.Version;

    public float[] Embed(ImageData image)
    {
        var input = Preprocess(image);
        using var results = _session.Value.Run(
            [NamedOnnxValue.CreateFromTensor(InputName, input)],
            [OutputName]);

        // Output shape is [1, tokens, size]; the first token is the CLS token. The size is
        // EmbeddingModel.Dimensions for the pinned model and larger for e.g. ViT-B in the Eval tool.
        var tokens = results[0].AsTensor<float>();
        var embedding = new float[tokens.Dimensions[2]];
        for (var i = 0; i < embedding.Length; i++)
        {
            embedding[i] = tokens[0, 0, i];
        }

        Normalize(embedding);
        return embedding;
    }

    public void Dispose()
    {
        if (_session.IsValueCreated)
        {
            _session.Value.Dispose();
        }
    }

    /// <summary>
    /// Resizes the whole image to 224×224 (no cropping, so that nothing of an elongated bag is lost)
    /// and produces a normalized RGB tensor in NCHW layout.
    /// </summary>
    private static DenseTensor<float> Preprocess(ImageData image)
    {
        ArgumentNullException.ThrowIfNull(image);
        using var source = image.ToMat();
        using var resized = new Mat();
        var shrinking = source.Width > InputSide && source.Height > InputSide;
        Cv2.Resize(
            source,
            resized,
            new Size(InputSide, InputSide),
            interpolation: shrinking ? InterpolationFlags.Area : InterpolationFlags.Cubic);

        var tensor = new DenseTensor<float>([1, 3, InputSide, InputSide]);
        // At() is fast enough here: there are only 224×224 pixels.
        for (var y = 0; y < InputSide; y++)
        {
            for (var x = 0; x < InputSide; x++)
            {
                var bgr = resized.At<Vec3b>(y, x);
                tensor[0, 0, y, x] = ((bgr.Item2 / 255f) - Mean[0]) / Std[0];
                tensor[0, 1, y, x] = ((bgr.Item1 / 255f) - Mean[1]) / Std[1];
                tensor[0, 2, y, x] = ((bgr.Item0 / 255f) - Mean[2]) / Std[2];
            }
        }

        return tensor;
    }

    private static void Normalize(float[] vector)
    {
        var norm = Math.Sqrt(vector.Sum(v => (double)v * v));
        if (norm <= 0)
        {
            throw new InvalidOperationException("The model returned a zero vector.");
        }

        for (var i = 0; i < vector.Length; i++)
        {
            vector[i] = (float)(vector[i] / norm);
        }
    }
}
