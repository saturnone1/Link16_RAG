namespace Link16Rag.Core.Models;

public sealed record IngestResponse(
    int DocumentsSeen,
    int ChunksIndexed,
    IReadOnlyList<string> Skipped);
