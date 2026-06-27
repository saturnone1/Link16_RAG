namespace Link16Rag.Core.Embeddings;

public interface IEmbedder
{
    IReadOnlyList<double[]> Embed(IReadOnlyList<string> texts);
}
