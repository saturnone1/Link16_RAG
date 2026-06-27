using Link16Rag.Core.Models;
using Link16Rag.Core.Storage;

namespace Link16Rag.Core.Tests;

public sealed class SqliteVectorStoreTests
{
    [Fact]
    public void QueryReturnsNearestChunk()
    {
        using var temp = new TempWorkspace();
        var store = new SqliteVectorStore(Path.Combine(temp.Path, "rag.sqlite3"));
        var chunks = new[]
        {
            new Chunk("a", "alpha", new Dictionary<string, string> { ["source"] = "a.txt" }),
            new Chunk("b", "beta", new Dictionary<string, string> { ["source"] = "b.txt" }),
        };

        store.Upsert(chunks, [[1.0, 0.0], [0.0, 1.0]]);
        var results = store.Query([1.0, 0.0], topK: 1);

        Assert.Equal("a", results[0].ChunkId);
    }
}
