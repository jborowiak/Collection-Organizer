using System.Globalization;
using System.Net;
using System.Text;

namespace SugarBags.Eval;

/// <summary>Shows every failed query next to the expected bag and the bags ranked above it.</summary>
internal static class HtmlReport
{
    private const int WrongBagsShown = 5;

    private const string Style = """
        body { font-family: system-ui, sans-serif; margin: 24px; color: #222; background: #fff; }
        pre { background: #f4f4f4; padding: 16px; overflow-x: auto; }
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
            .Append("</style></head><body><h1>Evaluation report</h1>");

        var failures = result.Queries.Where(q => q.Rank > 1).OrderByDescending(q => q.Rank).ToList();
        html.Append(Invariant($"<p>Recall@1 <b>{result.Recall(1):P1}</b>, Recall@5 <b>{result.Recall(5):P1}</b>. "))
            .Append("Blue: query. Green: expected bag. Red: wrong bags ranked above it. ")
            .Append("Each photo is shown with the detected outline, followed by the image given to the model.</p>")
            .Append(Invariant($"<h2>Failed queries: {failures.Count}</h2>"));

        foreach (var failure in failures)
        {
            html.Append("<div class=\"row\">");
            Figure(html, "query", failure.Query, Invariant($"Query {failure.Query.Photo.Id}"), withOriginal: true);
            Figure(html, "expected", failure.Expected.Bag,
                Invariant($"Expected {failure.Expected.Bag.Photo.Id}: rank {failure.Rank}, score {failure.Expected.Score:F3}"),
                withOriginal: true);
            foreach (var (wrong, index) in failure.Ranking.Take(Math.Min(WrongBagsShown, failure.Rank - 1)).Select((c, i) => (c, i)))
            {
                Figure(html, "wrong", wrong.Bag,
                    Invariant($"#{index + 1}: {wrong.Bag.Photo.Id}, score {wrong.Score:F3}"), withOriginal: false);
            }

            html.Append("</div>");
        }

        html.Append("<h2>Distractors (bags not in the collection), most similar first</h2>");
        foreach (var (photo, top) in result.Distractors.OrderByDescending(d => d.Top.Score))
        {
            html.Append("<div class=\"row\">");
            Figure(html, "query", photo, photo.Photo.Id, withOriginal: true);
            Figure(html, "wrong", top.Bag, Invariant($"Closest: {top.Bag.Photo.Id}, score {top.Score:F3}"), withOriginal: false);
            html.Append("</div>");
        }

        html.Append("<h2>Summary</h2><pre>").Append(WebUtility.HtmlEncode(summary)).Append("</pre></body></html>");
        return html.ToString();
    }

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
