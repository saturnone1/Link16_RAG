namespace Link16Rag.Core.Embeddings;

public static class EmbedderFactory
{
    public static IEmbedder Create(string provider, int dimensions)
    {
        return provider switch
        {
            "local_hash" => new LocalHashEmbedder(dimensions),
            _ => throw new NotSupportedException($"Unsupported embedding provider: {provider}"),
        };
    }
}
