using System.Text.Json;
using Link16Rag.Core;
using Link16Rag.Core.Configuration;
using Link16Rag.Core.Services;
using Microsoft.AspNetCore.Http.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<JsonOptions>(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
});

var ragOptions = builder.Configuration.GetSection("Rag").Get<RagOptions>() ?? new RagOptions();
ApplyLegacyEnvironmentVariables(ragOptions);
builder.Services.AddLink16RagCore(ragOptions);

var app = builder.Build();

app.MapGet("/health", (RagService ragService) => Results.Ok(ragService.Health()));

app.MapGet("/documents", (RagService ragService) => Results.Ok(ragService.ListDocuments()));

app.MapPost("/ingest", (IngestRequest request, RagService ragService) =>
{
    var response = ragService.Ingest(request.Path, request.Reset);
    return Results.Ok(response);
});

app.MapPost("/query", (QueryRequest request, RagService ragService) =>
{
    if (string.IsNullOrWhiteSpace(request.Question))
    {
        return Results.BadRequest(new { error = "question is required" });
    }

    if (request.TopK is < 1 or > 20)
    {
        return Results.BadRequest(new { error = "top_k must be between 1 and 20" });
    }

    var response = ragService.Query(request.Question, request.TopK);
    return Results.Ok(response);
});

app.Run();

static void ApplyLegacyEnvironmentVariables(RagOptions options)
{
    options.DocsDir = Environment.GetEnvironmentVariable("RAG_DOCS_DIR") ?? options.DocsDir;
    options.DataDir = Environment.GetEnvironmentVariable("RAG_DATA_DIR") ?? options.DataDir;
    options.DbPath = Environment.GetEnvironmentVariable("RAG_DB_PATH") ?? options.DbPath;
    options.EmbeddingProvider = Environment.GetEnvironmentVariable("RAG_EMBEDDING_PROVIDER") ?? options.EmbeddingProvider;

    ApplyInt("RAG_CHUNK_SIZE", value => options.ChunkSize = value);
    ApplyInt("RAG_CHUNK_OVERLAP", value => options.ChunkOverlap = value);
    ApplyInt("RAG_TOP_K", value => options.TopK = value);
    ApplyInt("RAG_EMBEDDING_DIM", value => options.EmbeddingDim = value);
}

static void ApplyInt(string name, Action<int> apply)
{
    var raw = Environment.GetEnvironmentVariable(name);
    if (int.TryParse(raw, out var value))
    {
        apply(value);
    }
}

public sealed record IngestRequest(string? Path = null, bool Reset = false);

public sealed record QueryRequest(string Question, int? TopK = null);
