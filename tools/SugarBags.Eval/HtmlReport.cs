using System.Globalization;
using System.Net;
using System.Text;
using SugarBags.Application.DuplicateDetection;

namespace SugarBags.Eval;

/// <summary>
/// Shows every query that failed or raised a false "very likely the same", next to the expected
/// bag and the bags ranked above it.
/// </summary>
internal static class HtmlReport
{
    private const int WrongBagsShown = 5;

    private const string Style = """
        body { font-family: system-ui, sans-serif; margin: 24px; color: #222; background: #fff; }
        pre { background: #f4f4f4; padding: 16px; overflow-x: auto; }
        table { border-collapse: collapse; margin-bottom: 16px; }
        td, th { border: 1px solid #ccc; padding: 4px 10px; text-align: left; }
        .row { display: flex; flex-wrap: wrap; gap: 12px; align-items: flex-start; border-top: 1px solid #ccc; padding: 16px 0; }
        figure { margin: 0; padding: 8px; border: 3px solid #ddd; border-radius: 6px; max-width: 240px; }
        figure.query { border-color: #2b6cb0; }
        figure.expected { border-color: #2f855a; }
        figure.wrong { border-color: #c53030; }
        img { display: block; max-width: 220px; margin-bottom: 6px; }
        figcaption { font-size: 13px; }
        """;

    public static string Create(EvaluationResult result, string summary)
    {
        var html = new StringBuilder();
        html.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Evaluation report</title><style>")
            .Append(Style)
            .Append("</style></head><body><h1>Evaluation report</h1>")
            .Append("<p>Blue: query. Green: expected bag. Red: wrong bags. ")
            .Append("Each photo is shown with the outline used, followed by the cut-out given to the model.</p>");

        Comparison(html, result);

        var failures = result.Queries.Where(q => q.Stage2Rank != 1)
            .OrderByDescending(q => q.Stage2Rank ?? int.MaxValue).ToList();
        html.Append(Invariant($"<h2>Failed queries (stage 1+2): {failures.Count}</h2>"));
        foreach (var failure in failures)
        {
            var above = failure.Check.Shortlist
                .Take(Math.Min(WrongBagsShown, (failure.Stage2Rank ?? int.MaxValue) - 1));
            Row(html, result, failure, above);
        }

        var falseHigh = result.Queries.Where(q => q.FalseHigh.Any()).ToList();
        html.Append(Invariant($"<h2>Queries with a wrong bag \"very likely the same\": {falseHigh.Count}</h2>"));
        foreach (var query in falseHigh)
        {
            Row(html, result, query, query.FalseHigh.Take(WrongBagsShown));
        }

        html.Append("<h2>Distractors (bags not in the collection), highest score first</h2>");
        foreach (var distractor in result.Distractors.OrderByDescending(d => d.Check.Shortlist.FirstOrDefault()?.Score ?? 0))
        {
            html.Append("<div class=\"row\">");
            Figure(html, "query", distractor.Photo, distractor.Photo.Photo.Id, withOriginal: true);
            if (distractor.Check.Shortlist.Count > 0)
            {
                var top = distractor.Check.Shortlist[0];
                Figure(html, "wrong", result.Bag(top.ItemId).Picture,
                    Caption("Closest", result, top), withOriginal: false);
            }

            html.Append("</div>");
        }

        html.Append("<h2>Summary</h2><pre>").Append(WebUtility.HtmlEncode(summary)).Append("</pre></body></html>");
        return html.ToString();
    }

    private static void Comparison(StringBuilder html, EvaluationResult result)
    {
        var total = result.Queries.Count;
        html.Append("<table><tr><th></th><th>Stage 1 only</th><th>Stage 1+2</th></tr>");
        foreach (var top in new[] { 1, 5 })
        {
            html.Append(Invariant($"<tr><td>Recall@{top}</td>"))
                .Append(Invariant($"<td>{(double)result.Queries.Count(q => q.Stage1Rank <= top) / total:P1}</td>"))
                .Append(Invariant($"<td>{(double)result.Queries.Count(q => q.Stage2Rank <= top) / total:P1}</td></tr>"));
        }

        html.Append("</table>");
    }

    private static void Row(StringBuilder html, EvaluationResult result, QueryResult query, IEnumerable<ScoredCandidate> wrong)
    {
        html.Append("<div class=\"row\">");
        Figure(html, "query", query.Query, Invariant($"Query {query.Query.Photo.Id}"), withOriginal: true);

        var expected = Invariant($"Expected {query.Expected.Picture.Photo.Id}: rank {SummaryReport.Position(query.Stage2Rank)} (stage 1: {query.Stage1Rank})");
        if (query.Scored is { } scored)
        {
            expected += Invariant($", {Details(scored)}");
        }

        Figure(html, "expected", query.Expected.Picture, expected, withOriginal: true);
        foreach (var candidate in wrong.Where(c => c.ItemId != query.Expected.ItemId))
        {
            Figure(html, "wrong", result.Bag(candidate.ItemId).Picture,
                Caption(Invariant($"#{query.Stage2RankOf(candidate.ItemId)}"), result, candidate), withOriginal: false);
        }

        html.Append("</div>");
    }

    private static string Caption(string prefix, EvaluationResult result, ScoredCandidate candidate) =>
        $"{prefix}: {result.Bag(candidate.ItemId).Picture.Photo.Id}, {Details(candidate)}";

    private static string Details(ScoredCandidate c) => Invariant(
        $"score {c.Score:F3}, similarity {c.Signals.VisualSimilarity:F3}, inliers {c.Signals.Inliers}, {c.Tier}");

    private static void Figure(StringBuilder html, string kind, ProcessedPhoto photo, string caption, bool withOriginal)
    {
        html.Append("<figure class=\"").Append(kind).Append("\">");
        if (withOriginal)
        {
            html.Append("<img alt=\"photo\" src=\"").Append(photo.OriginalThumbnail).Append("\">");
        }

        html.Append("<img alt=\"model input\" src=\"").Append(photo.CropThumbnail).Append("\"><figcaption>")
            .Append(WebUtility.HtmlEncode(caption));
        if (photo.CornersFound == false)
        {
            html.Append("<br>no corners found");
        }

        html.Append("</figcaption></figure>");
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
