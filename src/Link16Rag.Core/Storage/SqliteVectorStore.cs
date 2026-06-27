using System.Text.Json;
using Link16Rag.Core.Models;
using Microsoft.Data.Sqlite;

namespace Link16Rag.Core.Storage;

public sealed class SqliteVectorStore : IVectorStore
{
    private readonly string dbPath;

    public SqliteVectorStore(string dbPath)
    {
        this.dbPath = dbPath;
        var parent = Path.GetDirectoryName(dbPath);
        if (!string.IsNullOrWhiteSpace(parent))
        {
            Directory.CreateDirectory(parent);
        }

        Initialize();
    }

    public void Reset()
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM chunks";
        command.ExecuteNonQuery();
    }

    public void Upsert(IReadOnlyList<Chunk> chunks, IReadOnlyList<double[]> embeddings)
    {
        if (chunks.Count != embeddings.Count)
        {
            throw new ArgumentException("chunks and embeddings must have the same count.");
        }

        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        foreach (var pair in chunks.Zip(embeddings))
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO chunks (chunk_id, text, metadata, embedding)
                VALUES ($chunk_id, $text, $metadata, $embedding)
                ON CONFLICT(chunk_id) DO UPDATE SET
                    text = excluded.text,
                    metadata = excluded.metadata,
                    embedding = excluded.embedding
                """;
            command.Parameters.AddWithValue("$chunk_id", pair.First.ChunkId);
            command.Parameters.AddWithValue("$text", pair.First.Text);
            command.Parameters.AddWithValue("$metadata", JsonSerializer.Serialize(pair.First.Metadata));
            command.Parameters.AddWithValue("$embedding", JsonSerializer.Serialize(pair.Second));
            command.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public IReadOnlyList<SourceChunk> Query(double[] embedding, int topK)
    {
        // TODO(Link16 docs): Replace full-scan cosine search with a vector index such as Qdrant, FAISS, Chroma, or pgvector for large corpora.
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT chunk_id, text, metadata, embedding FROM chunks";

        using var reader = command.ExecuteReader();
        var matches = new List<SourceChunk>();
        while (reader.Read())
        {
            var storedEmbedding = JsonSerializer.Deserialize<double[]>(reader.GetString(3)) ?? [];
            var metadata = JsonSerializer.Deserialize<Dictionary<string, string>>(reader.GetString(2))
                ?? new Dictionary<string, string>();
            matches.Add(new SourceChunk(
                reader.GetString(0),
                CosineSimilarity(embedding, storedEmbedding),
                reader.GetString(1),
                metadata));
        }

        return matches
            .OrderByDescending(match => match.Score)
            .Take(topK)
            .ToList();
    }

    public int CountChunks()
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM chunks";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public IReadOnlyList<DocumentSummary> ListDocuments()
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT metadata FROM chunks";

        using var reader = command.ExecuteReader();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        while (reader.Read())
        {
            var metadata = JsonSerializer.Deserialize<Dictionary<string, string>>(reader.GetString(0))
                ?? new Dictionary<string, string>();
            var source = metadata.GetValueOrDefault("source", "unknown");
            counts[source] = counts.GetValueOrDefault(source) + 1;
        }

        return counts
            .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .Select(item => new DocumentSummary(item.Key, item.Value))
            .ToList();
    }

    public static double CosineSimilarity(IReadOnlyList<double> left, IReadOnlyList<double> right)
    {
        var length = Math.Min(left.Count, right.Count);
        var dot = 0.0;
        for (var i = 0; i < length; i++)
        {
            dot += left[i] * right[i];
        }

        var leftNorm = Math.Sqrt(left.Sum(item => item * item));
        var rightNorm = Math.Sqrt(right.Sum(item => item * item));
        return leftNorm == 0 || rightNorm == 0 ? 0.0 : dot / (leftNorm * rightNorm);
    }

    private SqliteConnection Connect()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Pooling = false,
        }.ToString();
        var connection = new SqliteConnection(connectionString);
        connection.Open();
        return connection;
    }

    private void Initialize()
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS chunks (
                chunk_id TEXT PRIMARY KEY,
                text TEXT NOT NULL,
                metadata TEXT NOT NULL,
                embedding TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_chunks_id ON chunks(chunk_id);
            """;
        command.ExecuteNonQuery();
    }
}
