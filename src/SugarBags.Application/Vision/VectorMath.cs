namespace SugarBags.Application.Vision;

public static class VectorMath
{
    /// <summary>The cosine similarity of two embeddings of length 1, which is their dot product.</summary>
    public static double CosineOfNormalized(float[] a, float[] b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a.Length != b.Length)
        {
            throw new ArgumentException("The embeddings have different lengths.", nameof(b));
        }

        double sum = 0;
        for (var i = 0; i < a.Length; i++)
        {
            sum += a[i] * b[i];
        }

        return sum;
    }
}
