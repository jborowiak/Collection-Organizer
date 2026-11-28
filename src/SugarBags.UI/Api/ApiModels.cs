namespace SugarBags.UI.Api;

// The client's own copies of what the API sends (architecture §7). The UI does not reference the
// server projects, so that it can run in a browser or a native app alike.

/// <summary>Answer of <c>GET /api/stats</c>.</summary>
public sealed record CollectionStats(int ItemCount, int ItemsWithPhotos, double ShareWithPhotos);
