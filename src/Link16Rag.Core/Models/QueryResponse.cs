namespace Link16Rag.Core.Models;

public sealed record SourceChunk(
    string ChunkId,
    double Score,
    string Text,
    IReadOnlyDictionary<string, string> Metadata);

public sealed record QueryResponse(
    string Answer,
    IReadOnlyList<SourceChunk> Sources);
