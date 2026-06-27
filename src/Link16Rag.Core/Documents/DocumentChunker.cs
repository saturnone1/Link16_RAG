using System.Security.Cryptography;
using System.Text;
using Link16Rag.Core.Models;

namespace Link16Rag.Core.Documents;

public interface IDocumentChunker
{
    IReadOnlyList<Chunk> Chunk(LoadedDocument document, int chunkSize, int overlap);
}

public sealed class DocumentChunker : IDocumentChunker
{
    public IReadOnlyList<Chunk> Chunk(LoadedDocument document, int chunkSize, int overlap)
    {
        if (chunkSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(chunkSize), "chunkSize must be greater than zero.");
        }

        if (overlap < 0 || overlap >= chunkSize)
        {
            throw new ArgumentOutOfRangeException(nameof(overlap), "overlap must be non-negative and smaller than chunkSize.");
        }

        // TODO(Link16 docs): Replace paragraph chunking with Link 16-aware section/message/table chunking when document structure is known.
        var paragraphs = document.Text
            .Split("\n\n", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        var chunks = new List<Chunk>();
        var current = string.Empty;

        foreach (var item in paragraphs)
        {
            var paragraph = item;
            var candidate = string.IsNullOrEmpty(current)
                ? paragraph
                : $"{current}\n\n{paragraph}".Trim();

            if (candidate.Length <= chunkSize)
            {
                current = candidate;
                continue;
            }

            if (!string.IsNullOrEmpty(current))
            {
                chunks.Add(MakeChunk(document, current, chunks.Count));
                current = Tail(current, overlap);
            }

            while (paragraph.Length > chunkSize)
            {
                var piece = paragraph[..chunkSize].Trim();
                chunks.Add(MakeChunk(document, piece, chunks.Count));
                paragraph = paragraph[(chunkSize - overlap)..].Trim();
            }

            current = string.IsNullOrEmpty(current)
                ? paragraph
                : $"{current}\n\n{paragraph}".Trim();
        }

        if (!string.IsNullOrEmpty(current))
        {
            chunks.Add(MakeChunk(document, current, chunks.Count));
        }

        return chunks;
    }

    private static Chunk MakeChunk(LoadedDocument document, string text, int index)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{document.DocumentId}:{index}:{text}"));
        var metadata = new Dictionary<string, string>(document.Metadata)
        {
            ["document_id"] = document.DocumentId,
            ["chunk_index"] = index.ToString(),
        };

        return new Chunk(Convert.ToHexString(bytes).ToLowerInvariant()[..24], text, metadata);
    }

    private static string Tail(string text, int size)
    {
        if (size == 0)
        {
            return string.Empty;
        }

        return text.Length <= size ? text.Trim() : text[^size..].Trim();
    }
}
