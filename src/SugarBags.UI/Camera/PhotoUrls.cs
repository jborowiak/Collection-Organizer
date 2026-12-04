using Microsoft.JSInterop;

namespace SugarBags.UI.Camera;

/// <param name="Url">The bag as it stood in the photo.</param>
/// <param name="CompareUrl">The bag with its long side horizontal; may be the same URL.</param>
public sealed record CutOut(string Url, string CompareUrl);

/// <summary>Browser-side work on photos (wwwroot/photo.js): object URLs, a small copy, the cut-out.</summary>
public sealed class PhotoUrls(IJSRuntime js) : IAsyncDisposable
{
    private IJSObjectReference? _module;

    private async ValueTask<IJSObjectReference> ModuleAsync() =>
        _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./_content/SugarBags.UI/photo.js");

    /// <summary>A URL that shows the photo; free it with <see cref="RevokeAsync"/>.</summary>
    public async Task<string> CreateAsync(CapturedPhoto photo) =>
        await (await ModuleAsync()).InvokeAsync<string>("createUrl", photo.Content, photo.ContentType);

    /// <summary>A JPEG copy whose long side is at most <paramref name="maxSide"/> pixels.</summary>
    public async Task<byte[]> DownscaleAsync(string url, int maxSide) =>
        await (await ModuleAsync()).InvokeAsync<byte[]>("downscale", url, maxSide);

    /// <summary>The flattened bag inside the corners, as object URLs to free.</summary>
    public async Task<CutOut> FlattenAsync(string url, IReadOnlyList<double> corners) =>
        await (await ModuleAsync()).InvokeAsync<CutOut>("flatten", url, corners);

    public async Task RevokeAsync(params string?[] urls)
    {
        try
        {
            var module = await ModuleAsync();
            foreach (var url in urls.Where(u => u is not null))
            {
                await module.InvokeVoidAsync("revokeUrl", url);
            }
        }
        catch (JSDisconnectedException)
        {
            // The page is gone, and its URLs with it.
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_module is not null)
            {
                await _module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // The page is gone.
        }
    }
}
