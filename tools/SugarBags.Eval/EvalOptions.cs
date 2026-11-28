namespace SugarBags.Eval;

internal sealed record EvalOptions(string DataFolder, string ModelPath, string OutputFolder, bool Crop, string? CornersPath = null)
{
    public const string Usage = """
        Usage: dotnet run --project tools/SugarBags.Eval -- [options]

          --data <folder>   Test set (default: testdata)
          --model <path>    ONNX model (default: models/dinov2-small.onnx)
          --out <folder>    Where results go (default: eval-results)
          --no-crop         Skip corner detection and use the whole photo
          --corners <file>  Hand-marked corners that replace detection for the listed photos
        """;

    public static EvalOptions Parse(string[] args)
    {
        var options = new EvalOptions("testdata", Path.Combine("models", "dinov2-small.onnx"), "eval-results", true);
        for (var i = 0; i < args.Length; i++)
        {
            string Value() => i + 1 < args.Length
                ? args[++i]
                : throw new ArgumentException($"{args[i]} needs a value.");

            options = args[i] switch
            {
                "--data" => options with { DataFolder = Value() },
                "--model" => options with { ModelPath = Value() },
                "--out" => options with { OutputFolder = Value() },
                "--no-crop" => options with { Crop = false },
                "--corners" => options with { CornersPath = Value() },
                _ => throw new ArgumentException($"Unknown option: {args[i]}"),
            };
        }

        if (!options.Crop && options.CornersPath is not null)
        {
            throw new ArgumentException("--corners cannot be combined with --no-crop.");
        }

        return options;
    }
}
