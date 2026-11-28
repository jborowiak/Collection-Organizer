using System.Text;
using SugarBags.Application.DuplicateDetection;
using SugarBags.Eval;
using SugarBags.Vision;

if (args is ["--help"] or ["-h"])
{
    Console.WriteLine(EvalOptions.Usage);
    return 0;
}

try
{
    var options = EvalOptions.Parse(args);
    var testSet = TestSet.Load(options.DataFolder);
    using var embedder = new Dinov2Embedder(options.ModelPath);
    var preparer = new BagImagePreparer(options.Crop ? new ColorCornerDetector() : null);
    var verifier = new SiftVerifier();
    var detection = new DuplicateDetectionOptions();
    var marked = options.CornersPath is null ? MarkedCorners.None : MarkedCorners.Load(options.CornersPath, testSet);

    var result = await EvaluationResult.RunAsync(
        testSet,
        new PhotoProcessor(preparer, embedder, verifier, options.Crop),
        retriever => new DuplicateDetectionPipeline(preparer, embedder, verifier, retriever, detection),
        marked,
        detection,
        Console.WriteLine);
    var summary = SummaryReport.Create(result, options, detection, Calibration.Propose(result), marked.Count);

    var folder = Path.Combine(options.OutputFolder, DateTime.Now.ToString("yyyyMMdd-HHmmss"));
    Directory.CreateDirectory(folder);
    File.WriteAllText(Path.Combine(folder, "summary.md"), summary, Encoding.UTF8);
    File.WriteAllText(Path.Combine(folder, "report.html"), HtmlReport.Create(result, summary), Encoding.UTF8);

    Console.OutputEncoding = Encoding.UTF8;
    Console.WriteLine();
    Console.WriteLine(summary);
    Console.WriteLine($"Results written to {Path.GetFullPath(folder)}");
    return 0;
}
catch (Exception exception) when (exception is ArgumentException or IOException or InvalidDataException)
{
    Console.Error.WriteLine($"Error: {exception.Message}");
    Console.Error.WriteLine(EvalOptions.Usage);
    return 1;
}
