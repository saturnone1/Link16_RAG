using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Link16Rag.Core.Embeddings;

public sealed partial class LocalHashEmbedder : IEmbedder
{
    private readonly int dimensions;

    public LocalHashEmbedder(int dimensions)
    {
        if (dimensions <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dimensions), "dimensions must be greater than zero.");
        }

        this.dimensions = dimensions;
    }

    public IReadOnlyList<double[]> Embed(IReadOnlyList<string> texts)
    {
        return texts.Select(EmbedOne).ToList();
    }

    private double[] EmbedOne(string text)
    {
        var vector = new double[dimensions];
        foreach (Match match in TokenPattern().Matches(text.ToLowerInvariant()))
        {
            var digest = SHA256.HashData(Encoding.UTF8.GetBytes(match.Value));
            var value = BitConverter.ToUInt64(digest.AsSpan(0, 8));
            var index = (int)(value % (ulong)dimensions);
            var sign = (value & 1) == 1 ? 1.0 : -1.0;
            vector[index] += sign;
        }

        var norm = Math.Sqrt(vector.Sum(item => item * item));
        if (norm == 0)
        {
            return vector;
        }

        for (var i = 0; i < vector.Length; i++)
        {
            vector[i] /= norm;
        }

        return vector;
    }

    [GeneratedRegex("[\\w가-힣]+", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();
}
