namespace Link16Rag.Core.Configuration;

public sealed class RagOptions
{
    public string DocsDir { get; set; } = "docs";

    public string DataDir { get; set; } = "data";

    public string DbPath { get; set; } = "data/rag.sqlite3";

    public int ChunkSize { get; set; } = 1200;

    public int ChunkOverlap { get; set; } = 180;

    public int TopK { get; set; } = 5;

    public int EmbeddingDim { get; set; } = 384;

    public string EmbeddingProvider { get; set; } = "local_hash";
}
