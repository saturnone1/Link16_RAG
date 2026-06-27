using Link16Rag.Core.Documents;
using Link16Rag.Core.Models;

namespace Link16Rag.Core.Tests;

public sealed class DocumentChunkerTests
{
    [Fact]
    public void ChunkPreservesMetadataAndDocumentId()
    {
        var document = new LoadedDocument(
            "sample.txt",
            "First paragraph.\n\nSecond paragraph with more detail.",
            new Dictionary<string, string> { ["source"] = "sample.txt" });

        var chunks = new DocumentChunker().Chunk(document, chunkSize: 30, overlap: 5);

        Assert.NotEmpty(chunks);
        Assert.Equal("sample.txt", chunks[0].Metadata["source"]);
        Assert.Equal(document.DocumentId, chunks[0].Metadata["document_id"]);
    }
}
