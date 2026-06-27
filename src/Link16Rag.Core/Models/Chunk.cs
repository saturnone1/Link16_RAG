namespace Link16Rag.Core.Models;

public sealed record Chunk(
    string ChunkId,
    string Text,
    IReadOnlyDictionary<string, string> Metadata);
