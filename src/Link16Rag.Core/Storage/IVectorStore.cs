using Link16Rag.Core.Models;

namespace Link16Rag.Core.Storage;

public interface IVectorStore
{
    void Reset();

    void Upsert(IReadOnlyList<Chunk> chunks, IReadOnlyList<double[]> embeddings);

    IReadOnlyList<SourceChunk> Query(double[] embedding, int topK);

    int CountChunks();

    IReadOnlyList<DocumentSummary> ListDocuments();
}
