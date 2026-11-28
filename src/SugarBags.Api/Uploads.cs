using Microsoft.AspNetCore.Mvc;
using SugarBags.Application.Catalog;

namespace SugarBags.Api;

/// <summary>What the endpoints that receive photos have in common.</summary>
public static class Uploads
{
    /// <summary>A photo plus the other fields.</summary>
    private const long MaxRequestBytes = PhotoFile.MaxBytes + (1024 * 1024);

    public static RouteHandlerBuilder AcceptsPhoto(this RouteHandlerBuilder endpoint) =>
        endpoint
            // No antiforgery tokens: they protect cookie sign-in, which this API will not use.
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes));

    public static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream();
        await file.CopyToAsync(content, cancellationToken);
        return content.ToArray();
    }
}
