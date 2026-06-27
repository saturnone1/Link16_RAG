using Link16Rag.Core.Configuration;
using Link16Rag.Core.Documents;
using Link16Rag.Core.Embeddings;
using Link16Rag.Core.Services;
using Link16Rag.Core.Storage;

namespace Link16Rag.Core.Tests;

public sealed class RagServiceTests
{
    [Fact]
    public void IngestEmptyDocsDirectoryDoesNotFail()
    {
        using var temp = new TempWorkspace();
        var docs = Path.Combine(temp.Path, "docs");
        Directory.CreateDirectory(docs);

        var options = new RagOptions
        {
            DocsDir = docs,
            DataDir = temp.Path,
            DbPath = Path.Combine(temp.Path, "rag.sqlite3"),
        };
        var service = CreateService(options);

        var response = service.Ingest();

        Assert.Equal(0, response.DocumentsSeen);
        Assert.Equal(0, response.ChunksIndexed);
        Assert.Empty(response.Skipped);
    }

    [Fact]
    public void IngestAndQuerySampleText()
    {
        using var temp = new TempWorkspace();
        var docs = Path.Combine(temp.Path, "docs");
        Directory.CreateDirectory(docs);
        File.WriteAllText(Path.Combine(docs, "sample.txt"), "Alpha tactical data link paragraph.");

        var options = new RagOptions
        {
            DocsDir = docs,
            DataDir = temp.Path,
            DbPath = Path.Combine(temp.Path, "rag.sqlite3"),
            TopK = 3,
        };
        var service = CreateService(options);

        var ingest = service.Ingest(reset: true);
        var query = service.Query("Alpha data", topK: 1);

        Assert.Equal(1, ingest.DocumentsSeen);
        Assert.Equal(1, ingest.ChunksIndexed);
        Assert.Single(service.ListDocuments());
        Assert.Single(query.Sources);
    }

    private static RagService CreateService(RagOptions options)
    {
        return new RagService(
            options,
            new DocumentLoader(),
            new DocumentChunker(),
            new LocalHashEmbedder(options.EmbeddingDim),
            new SqliteVectorStore(options.DbPath));
    }
}
