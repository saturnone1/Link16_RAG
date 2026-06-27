using Link16Rag.Core.Embeddings;

namespace Link16Rag.Core.Tests;

public sealed class LocalHashEmbedderTests
{
    [Fact]
    public void EmbedIsDeterministic()
    {
        var embedder = new LocalHashEmbedder(32);

        var first = embedder.Embed(["alpha beta"])[0];
        var second = embedder.Embed(["alpha beta"])[0];

        Assert.Equal(first, second);
    }
}
