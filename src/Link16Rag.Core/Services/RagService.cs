using Link16Rag.Core.Configuration;
using Link16Rag.Core.Documents;
using Link16Rag.Core.Embeddings;
using Link16Rag.Core.Models;
using Link16Rag.Core.Storage;

namespace Link16Rag.Core.Services;

public sealed class RagService
{
    private readonly RagOptions options;
    private readonly IDocumentLoader documentLoader;
    private readonly IDocumentChunker documentChunker;
    private readonly IEmbedder embedder;
    private readonly IVectorStore vectorStore;

    public RagService(
        RagOptions options,
        IDocumentLoader documentLoader,
        IDocumentChunker documentChunker,
        IEmbedder embedder,
        IVectorStore vectorStore)
    {
        this.options = options;
        this.documentLoader = documentLoader;
        this.documentChunker = documentChunker;
        this.embedder = embedder;
        this.vectorStore = vectorStore;
    }

    public IngestResponse Ingest(string? path = null, bool reset = false)
    {
        var ingestPath = path ?? options.DocsDir;
        if (reset)
        {
            vectorStore.Reset();
        }

        var files = documentLoader.DiscoverFiles(ingestPath);
        var skipped = new List<string>();
        var chunksIndexed = 0;

        foreach (var file in files)
        {
            try
            {
                var document = documentLoader.Load(file);
                if (string.IsNullOrWhiteSpace(document.Text))
                {
                    skipped.Add($"{file}: empty after parsing");
                    continue;
                }

                var chunks = documentChunker.Chunk(document, options.ChunkSize, options.ChunkOverlap);
                var embeddings = embedder.Embed(chunks.Select(chunk => chunk.Text).ToList());
                vectorStore.Upsert(chunks, embeddings);
                chunksIndexed += chunks.Count;
            }
            catch (Exception exception)
            {
                skipped.Add($"{file}: {exception.Message}");
            }
        }

        return new IngestResponse(files.Count, chunksIndexed, skipped);
    }

    public QueryResponse Query(string question, int? topK = null)
    {
        var limit = topK ?? options.TopK;
        var queryEmbedding = embedder.Embed([question])[0];
        var sources = vectorStore
            .Query(queryEmbedding, limit)
            .Select(source => source with { Score = Math.Round(source.Score, 4) })
            .ToList();

        return new QueryResponse(BuildExtractiveAnswer(question, sources), sources);
    }

    public IReadOnlyList<DocumentSummary> ListDocuments() => vectorStore.ListDocuments();

    public HealthResponse Health()
    {
        var documents = vectorStore.ListDocuments();
        return new HealthResponse("ok", vectorStore.CountChunks(), documents.Count);
    }

    private static string BuildExtractiveAnswer(string question, IReadOnlyList<SourceChunk> sources)
    {
        if (sources.Count == 0)
        {
            return "색인된 문서에서 관련 근거를 찾지 못했습니다.";
        }

        // TODO(Link16 docs): Replace this extractive answer with a policy-approved local model or external LLM only after document handling rules are confirmed.
        var lines = new List<string>
        {
            "현재 서버는 문서 기반 검색 결과를 추출형으로 제공합니다.",
            $"질문: {question}",
            string.Empty,
            "가장 관련도가 높은 근거:",
        };

        foreach (var (source, index) in sources.Take(3).Select((source, index) => (source, index + 1)))
        {
            var sourceName = source.Metadata.GetValueOrDefault("filename", source.Metadata.GetValueOrDefault("source", "unknown"));
            var preview = string.Join(' ', source.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (preview.Length > 700)
            {
                preview = preview[..700];
            }

            lines.Add($"{index}. {sourceName} (score={source.Score}): {preview}");
        }

        return string.Join('\n', lines);
    }
}
