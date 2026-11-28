using System.Text;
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
    ICornerDetector? detector = options.Crop ? new ColorCornerDetector() : null;

    var marked = options.CornersPath is null ? MarkedCorners.None : MarkedCorners.Load(options.CornersPath, testSet);

    var result = EvaluationResult.Run(testSet, new PhotoProcessor(embedder, detector, marked), Console.WriteLine);
    var summary = SummaryReport.Create(result, options, marked.Count);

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
