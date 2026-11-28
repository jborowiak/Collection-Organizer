using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace SugarBags.Infrastructure.Persistence;

/// <summary>Lets change tracking compare embeddings by value instead of by reference.</summary>
internal static class FloatArrayComparer
{
    public static ValueComparer<float[]> Instance { get; } = new(
        (a, b) => a == b || (a != null && b != null && a.SequenceEqual(b)),
        v => v.Aggregate(0, (hash, x) => HashCode.Combine(hash, x)),
        v => v.ToArray());
}
